using Microsoft.EntityFrameworkCore;
using PaymentReconciler.Data;
using PaymentReconciler.Domain;
using PaymentReconciler.Erp;
using PaymentReconciler.Matching;
using PaymentReconciler.Parsing;

namespace PaymentReconciler.Services;

public record ImportResult(int ImportId, int Lines, int Proposed, int Unmatched);

public class ReconciliationException(string message) : Exception(message);

/// <summary>Import → propose → human review → post to ERP.</summary>
public class ReconciliationService(
    AppDbContext db,
    StatementParserRegistry parsers,
    PaymentMatcher matcher,
    IErpGateway erp,
    ILogger<ReconciliationService> logger)
{
    public async Task<ImportResult> ImportAsync(string bank, string fileName, Stream content, CancellationToken ct = default)
    {
        IReadOnlyList<ParsedLine> lines;
        using (var reader = new StreamReader(content))
            lines = parsers.Get(bank).Parse(reader);

        if (lines.Count == 0)
            throw new StatementFormatException("No incoming payments found in the file.");

        var import = new StatementImport { Bank = bank, FileName = Path.GetFileName(fileName) };
        var open = await db.Invoices.Where(i => i.Status == InvoiceStatus.Open).ToListAsync(ct);
        var alreadyProposed = await db.BankTransactions
            .Where(t => t.Status == TransactionStatus.Proposed && t.InvoiceId != null)
            .Select(t => t.InvoiceId!.Value).ToListAsync(ct);
        var taken = new HashSet<int>(alreadyProposed);

        foreach (var l in lines)
        {
            var tx = new BankTransaction { Date = l.Date, Amount = l.Amount, Reference = l.Reference, Description = l.Description };
            var best = matcher.Propose(tx, open.Where(i => !taken.Contains(i.Id)));
            if (best is not null)
            {
                tx.Status = TransactionStatus.Proposed;
                tx.InvoiceId = best.Invoice.Id;
                tx.MatchScore = best.Score;
                tx.MatchReason = best.Reason;
                taken.Add(best.Invoice.Id);
            }
            import.Transactions.Add(tx);
        }

        db.StatementImports.Add(import);
        await db.SaveChangesAsync(ct);

        var proposed = import.Transactions.Count(t => t.Status == TransactionStatus.Proposed);
        logger.LogInformation("Imported {Count} lines from {Bank} ({File}); {Proposed} proposed", lines.Count, bank, import.FileName, proposed);
        return new ImportResult(import.Id, lines.Count, proposed, lines.Count - proposed);
    }

    public async Task<IReadOnlyList<MatchCandidate>> CandidatesAsync(int transactionId, CancellationToken ct = default)
    {
        var tx = await GetAsync(transactionId, ct);
        var open = await db.Invoices.Where(i => i.Status == InvoiceStatus.Open).ToListAsync(ct);
        return matcher.Rank(tx, open);
    }

    /// <summary>Manual match chosen by the reviewer (amount must still be equal).</summary>
    public async Task AssignAsync(int transactionId, int invoiceId, CancellationToken ct = default)
    {
        var tx = await GetAsync(transactionId, ct);
        EnsurePending(tx);
        var invoice = await db.Invoices.FindAsync([invoiceId], ct) ?? throw new ReconciliationException("Invoice not found.");
        if (invoice.Status != InvoiceStatus.Open) throw new ReconciliationException($"Invoice {invoice.Number} is already paid.");
        if (invoice.Amount != tx.Amount) throw new ReconciliationException("Amounts differ; partial payments are not supported yet.");

        tx.InvoiceId = invoice.Id;
        tx.Status = TransactionStatus.Proposed;
        tx.MatchReason = "manual";
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> ApproveAsync(int transactionId, string reviewer, CancellationToken ct = default)
    {
        var tx = await db.BankTransactions.Include(t => t.Invoice).FirstOrDefaultAsync(t => t.Id == transactionId, ct)
                 ?? throw new ReconciliationException("Transaction not found.");
        if (tx.Status != TransactionStatus.Proposed || tx.Invoice is null)
            throw new ReconciliationException("Only proposed matches can be approved.");
        if (tx.Invoice.Status != InvoiceStatus.Open)
            throw new ReconciliationException($"Invoice {tx.Invoice.Number} is already paid.");

        var docId = await erp.PostIncomingPaymentAsync(tx.Invoice, tx, ct);

        tx.Invoice.Status = InvoiceStatus.Paid;
        tx.Invoice.ErpPaymentId = docId;
        tx.Status = TransactionStatus.Approved;
        tx.ReviewedBy = reviewer;
        tx.ReviewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return docId;
    }

    public async Task RejectAsync(int transactionId, string reviewer, CancellationToken ct = default)
    {
        var tx = await GetAsync(transactionId, ct);
        EnsurePending(tx);
        tx.Status = TransactionStatus.Rejected;
        tx.InvoiceId = null;
        tx.ReviewedBy = reviewer;
        tx.ReviewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private async Task<BankTransaction> GetAsync(int id, CancellationToken ct) =>
        await db.BankTransactions.FindAsync([id], ct) ?? throw new ReconciliationException("Transaction not found.");

    private static void EnsurePending(BankTransaction tx)
    {
        if (tx.Status is TransactionStatus.Approved or TransactionStatus.Rejected)
            throw new ReconciliationException("This transaction was already reviewed.");
    }
}
