using System.Globalization;

namespace PaymentReconciler.Parsing;

/// <summary>
/// Fictional "Banco Andino" layout (typical of local banks):
/// <c>Fecha;Concepto;Referencia;Débito;Crédito</c>, dates dd/MM/yyyy, amounts like 1.250.000,50.
/// </summary>
public class AndinoBankParser : IStatementParser
{
    // Explicit format so parsing does not depend on the server's culture/ICU data.
    private static readonly NumberFormatInfo LocalNumbers = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    public string Bank => "Banco Andino";

    public IReadOnlyList<ParsedLine> Parse(TextReader reader)
    {
        var result = new List<ParsedLine>();
        foreach (var (n, f) in Csv.ReadRows(reader, ';', 5))
        {
            if (!DateOnly.TryParseExact(f[0], "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                throw new StatementFormatException($"Line {n}: invalid date '{f[0]}' (expected dd/MM/yyyy).");

            var credit = ParseAmount(f[4], n);
            if (credit <= 0) continue; // debits and empty credit cells are not payments

            result.Add(new ParsedLine(date, credit, f[2], f[1]));
        }
        return result;
    }

    private static decimal ParseAmount(string raw, int line)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        if (decimal.TryParse(raw, NumberStyles.Number, LocalNumbers, out var value)) return value;
        throw new StatementFormatException($"Line {line}: invalid amount '{raw}'.");
    }
}
