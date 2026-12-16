using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PaymentReconciler.Data;
using PaymentReconciler.Domain;
using PaymentReconciler.Erp;
using PaymentReconciler.Matching;
using PaymentReconciler.Parsing;
using PaymentReconciler.Services;

namespace PaymentReconciler.Tests;

public sealed class ReconciliationServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _db;
    private readonly ReconciliationService _svc;

    public ReconciliationServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        _db.Invoices.AddRange(
            new Invoice { Number = "F001-000101", Customer = "Ferretería El Tornillo", Amount = 1_250_000m, DueDate = new(2026, 12, 15) },
            new Invoice { Number = "F001-000104", Customer = "Panadería San José", Amount = 415_000m, DueDate = new(2026, 12, 18) });
        _db.SaveChanges();

        _svc = new ReconciliationService(_db, new StatementParserRegistry([new AndinoBankParser()]), new PaymentMatcher(),
            new SimulatedErpGateway(NullLogger<SimulatedErpGateway>.Instance), NullLogger<ReconciliationService>.Instance);
    }

    private const string Statement = """
        Fecha;Concepto;Referencia;Débito;Crédito
        15/12/2026;TRANSF. RECIBIDA;PAGO FACT F001-000101;;1.250.000
        16/12/2026;DEPOSITO EN EFECTIVO;SUC. CENTRO;;415.000
        """;

    private Task<ImportResult> ImportAsync(string csv = Statement) =>
        _svc.ImportAsync("Banco Andino", "extracto.csv", new MemoryStream(Encoding.UTF8.GetBytes(csv)));

    [Fact]
    public async Task Import_proposes_what_it_can_and_leaves_the_rest_unmatched()
    {
        var result = await ImportAsync();

        Assert.Equal(new ImportResult(result.ImportId, 2, 1, 1), result);
    }

    [Fact]
    public async Task Approve_posts_to_erp_and_closes_the_invoice()
    {
        await ImportAsync();
        var tx = await _db.BankTransactions.SingleAsync(t => t.Status == TransactionStatus.Proposed);

        var docId = await _svc.ApproveAsync(tx.Id, "tester");

        var invoice = await _db.Invoices.SingleAsync(i => i.Number == "F001-000101");
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(docId, invoice.ErpPaymentId);
        Assert.StartsWith("SIM-", docId);
    }

    [Fact]
    public async Task Same_invoice_cannot_be_paid_twice()
    {
        await ImportAsync();
        await ImportAsync(); // same statement uploaded again
        var proposed = await _db.BankTransactions.Where(t => t.Status == TransactionStatus.Proposed).ToListAsync();

        Assert.Single(proposed); // the second upload does not propose an invoice already proposed
        await _svc.ApproveAsync(proposed[0].Id, "tester");
        var duplicate = await _db.BankTransactions.FirstAsync(t => t.Status == TransactionStatus.Unmatched && t.Amount == 1_250_000m);
        await Assert.ThrowsAsync<ReconciliationException>(() => _svc.AssignAsync(duplicate.Id, proposed[0].InvoiceId!.Value));
    }

    [Fact]
    public async Task Reviewer_can_match_manually_then_approve()
    {
        await ImportAsync();
        var cash = await _db.BankTransactions.SingleAsync(t => t.Status == TransactionStatus.Unmatched);
        var candidates = await _svc.CandidatesAsync(cash.Id);

        await _svc.AssignAsync(cash.Id, candidates.Single().Invoice.Id);
        await _svc.ApproveAsync(cash.Id, "tester");

        Assert.Equal(InvoiceStatus.Paid, (await _db.Invoices.SingleAsync(i => i.Number == "F001-000104")).Status);
    }

    [Fact]
    public async Task Rejected_transaction_cannot_be_approved()
    {
        await ImportAsync();
        var tx = await _db.BankTransactions.SingleAsync(t => t.Status == TransactionStatus.Proposed);

        await _svc.RejectAsync(tx.Id, "tester");

        await Assert.ThrowsAsync<ReconciliationException>(() => _svc.ApproveAsync(tx.Id, "tester"));
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }
}
