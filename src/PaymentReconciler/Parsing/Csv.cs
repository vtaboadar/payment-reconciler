using System.Text;

namespace PaymentReconciler.Parsing;

/// <summary>Minimal CSV splitter: handles quoted fields and doubled quotes.</summary>
public static class Csv
{
    public static string[] Split(string line, char separator)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else sb.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == separator) { fields.Add(sb.ToString().Trim()); sb.Clear(); }
            else sb.Append(c);
        }
        fields.Add(sb.ToString().Trim());
        return [.. fields];
    }

    public static IEnumerable<(int LineNumber, string[] Fields)> ReadRows(TextReader reader, char separator, int expectedColumns)
    {
        var header = reader.ReadLine() ?? throw new StatementFormatException("The file is empty.");
        if (Split(header, separator).Length != expectedColumns)
            throw new StatementFormatException($"Expected {expectedColumns} columns separated by '{separator}'. Is this the right bank?");

        var lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var fields = Split(line, separator);
            if (fields.Length != expectedColumns)
                throw new StatementFormatException($"Line {lineNumber}: expected {expectedColumns} columns, found {fields.Length}.");
            yield return (lineNumber, fields);
        }
    }
}
