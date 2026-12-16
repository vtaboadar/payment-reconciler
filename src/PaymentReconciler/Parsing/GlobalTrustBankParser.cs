using System.Globalization;

namespace PaymentReconciler.Parsing;

/// <summary>
/// Fictional "Global Trust Bank" layout (typical of international banks):
/// <c>date,description,reference,amount</c>, ISO dates, invariant decimals, negative = debit.
/// </summary>
public class GlobalTrustBankParser : IStatementParser
{
    public string Bank => "Global Trust Bank";

    public IReadOnlyList<ParsedLine> Parse(TextReader reader)
    {
        var result = new List<ParsedLine>();
        foreach (var (n, f) in Csv.ReadRows(reader, ',', 4))
        {
            if (!DateOnly.TryParseExact(f[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                throw new StatementFormatException($"Line {n}: invalid date '{f[0]}' (expected yyyy-MM-dd).");
            if (!decimal.TryParse(f[3], NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount))
                throw new StatementFormatException($"Line {n}: invalid amount '{f[3]}'.");

            if (amount <= 0) continue;
            result.Add(new ParsedLine(date, amount, f[2], f[1]));
        }
        return result;
    }
}
