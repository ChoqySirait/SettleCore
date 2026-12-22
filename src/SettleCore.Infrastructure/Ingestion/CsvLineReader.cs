using System.Text;

namespace SettleCore.Infrastructure.Ingestion;

internal static class CsvLineReader
{
    public const int MaxRows = 50_000;
    private const int MaxRecordLength = 16_384;

    public static async IAsyncEnumerable<(int LineNumber, string RawLine, string[] Fields)> ReadRecordsAsync(
        Stream stream,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);

        int lineNumber = 0;
        int recordCount = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                yield break;
            }

            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (line.Length > MaxRecordLength)
            {
                throw new InvalidDataException(
                    $"CSV line {lineNumber} exceeds maximum allowed length of {MaxRecordLength} characters.");
            }

            recordCount++;
            if (recordCount > MaxRows)
            {
                throw new InvalidDataException(
                    $"CSV input exceeds maximum allowed row limit of {MaxRows} rows.");
            }

            string[] fields = ParseCsvLine(line);
            yield return (lineNumber, line, fields);
        }
    }

    public static string[] ParseCsvLine(string line)
    {
        List<string> fields = [];
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        if (inQuotes)
        {
            throw new FormatException("Unterminated quoted field in CSV line.");
        }

        fields.Add(current.ToString());
        return fields.ToArray();
    }

    public static string EscapeCsvField(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }
}
