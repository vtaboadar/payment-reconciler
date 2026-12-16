namespace PaymentReconciler.Parsing;

/// <summary>A credit line as read from a statement file, before it is stored.</summary>
public record ParsedLine(DateOnly Date, decimal Amount, string Reference, string Description);

public class StatementFormatException(string message) : Exception(message);

/// <summary>
/// One implementation per bank layout. Adding a bank = adding a class and registering it.
/// </summary>
public interface IStatementParser
{
    /// <summary>Name shown in the UI and stored with the import.</summary>
    string Bank { get; }

    /// <summary>Returns only incoming payments (credits); debits are ignored.</summary>
    IReadOnlyList<ParsedLine> Parse(TextReader reader);
}

public class StatementParserRegistry(IEnumerable<IStatementParser> parsers)
{
    private readonly Dictionary<string, IStatementParser> _byBank =
        parsers.ToDictionary(p => p.Bank, StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> Banks => _byBank.Keys.Order();

    public IStatementParser Get(string bank) =>
        _byBank.TryGetValue(bank, out var p) ? p : throw new StatementFormatException($"Unknown bank '{bank}'.");
}
