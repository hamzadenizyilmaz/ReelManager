using System.Text;

namespace ReelManager.Helpers;

internal static class Csv
{
    /// <summary>RFC 4180 with a UTF-8 marker for Excel. Cells that Excel would run as formulas are neutralized.</summary>
    internal static byte[] Write(IEnumerable<string> headers, IEnumerable<IEnumerable<string?>> rows)
    {
        var text = new StringBuilder().AppendJoin(',', headers).Append("\r\n");
        foreach (var row in rows) text.AppendJoin(',', row.Select(Escape)).Append("\r\n");
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    internal static string Escape(string? value)
    {
        var safe = SecurityHelper.SanitizeSpreadsheetCell(value);
        return safe.AsSpan().ContainsAny(',', '"', '\n') || safe.Contains('\r') ? $"\"{safe.Replace("\"", "\"\"")}\"" : safe;
    }

    /// <summary>Removes the marker added on export, so an exported file can be imported unchanged.</summary>
    internal static string Restore(string value) =>
        value.Length > 1 && value[0] == '\'' && value[1] is '=' or '+' or '-' or '@' ? value[1..] : value;
}
