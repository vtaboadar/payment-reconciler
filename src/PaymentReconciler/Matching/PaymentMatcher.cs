using PaymentReconciler.Domain;

namespace PaymentReconciler.Matching;

public record MatchCandidate(Invoice Invoice, int Score, string Reason);

/// <summary>
/// Scores open invoices against a bank credit. The amount must match exactly;
/// reference, customer name and date only add confidence. The matcher only proposes:
/// a person approves before anything is posted to the ERP.
/// </summary>
public class PaymentMatcher
{
    public const int ProposalThreshold = 50;
    public const int DateToleranceDays = 7;

    public IReadOnlyList<MatchCandidate> Rank(BankTransaction tx, IEnumerable<Invoice> openInvoices)
    {
        var text = Normalize($"{tx.Reference} {tx.Description}");
        var list = new List<MatchCandidate>();

        foreach (var inv in openInvoices.Where(i => i.Status == InvoiceStatus.Open && i.Amount == tx.Amount))
        {
            var score = 30; // exact amount
            var reasons = new List<string> { "amount" };

            if (ContainsInvoiceNumber(text, inv.Number)) { score += 50; reasons.Add("invoice number"); }
            if (ContainsCustomer(text, inv.Customer)) { score += 15; reasons.Add("customer"); }
            if (Math.Abs(tx.Date.DayNumber - inv.DueDate.DayNumber) <= DateToleranceDays) { score += 5; reasons.Add("date"); }

            list.Add(new MatchCandidate(inv, score, string.Join(" + ", reasons)));
        }

        return [.. list.OrderByDescending(c => c.Score).ThenBy(c => c.Invoice.DueDate)];
    }

    /// <summary>
    /// Best candidate if it clears the threshold and is not tied with another one
    /// (a tie means a person must decide).
    /// </summary>
    public MatchCandidate? Propose(BankTransaction tx, IEnumerable<Invoice> openInvoices)
    {
        var ranked = Rank(tx, openInvoices);
        if (ranked.Count == 0 || ranked[0].Score < ProposalThreshold) return null;
        if (ranked.Count > 1 && ranked[1].Score == ranked[0].Score) return null;
        return ranked[0];
    }

    private static bool ContainsInvoiceNumber(string text, string number)
    {
        var n = Normalize(number);
        if (text.Contains(n)) return true;
        // Customers often write only the sequential part: "000102" or "102".
        var seq = n.Split('-').Last().TrimStart('0');
        return seq.Length >= 3 && text.Split(' ').Any(t => t.TrimStart('0') == seq);
    }

    private static bool ContainsCustomer(string text, string customer) =>
        Normalize(customer).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 4)
            .Any(text.Contains);

    private static string Normalize(string s)
    {
        var formD = s.ToUpperInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var chars = formD.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                         .Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : ' ');
        return string.Join(' ', new string([.. chars]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
