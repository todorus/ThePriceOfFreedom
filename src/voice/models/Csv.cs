using System.Text;

namespace InteractiveFiction.Voice.Models;

/// <summary>
/// Writes comma-separated values (RFC 4180): a field with a comma, a quote or a line break is quoted, and its quotes
/// doubled. Rows end in CRLF, and line breaks inside a field stay LF, as spreadsheets expect.
/// </summary>
public static class Csv
{
    /// <summary>The byte order mark spreadsheet programs need to read a file as UTF-8. Put it before the text.</summary>
    public const string ByteOrderMark = "﻿";

    /// <summary>The table, a header row and then the rows, as CSV text.</summary>
    public static string Write(IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(rows);

        var text = new StringBuilder();
        Row(text, header);
        foreach (var row in rows)
        {
            if (row.Count != header.Count)
                throw new ArgumentException(
                    $"A row has {row.Count} fields, but the header has {header.Count}.", nameof(rows));
            Row(text, row);
        }
        return text.ToString();
    }

    /// <summary>One field, quoted when it needs to be.</summary>
    public static string Field(string? value)
    {
        var text = (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        return text.IndexOfAny([',', '"', '\n']) < 0 && text.Trim().Length == text.Length
            ? text
            : "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private static void Row(StringBuilder text, IReadOnlyList<string> fields)
    {
        text.AppendJoin(',', fields.Select(Field));
        text.Append("\r\n");
    }
}
