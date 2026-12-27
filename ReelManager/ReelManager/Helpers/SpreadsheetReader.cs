using System.Globalization;
using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using Microsoft.VisualBasic.FileIO;
namespace ReelManager.Helpers;

internal static class SqlText
{
    /// <summary>LIKE pattern for a literal search. Use with ESCAPE '\\'. Percent signs and underscores occur in part numbers.</summary>
    internal static string Contains(string text) =>
        "%" + text.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";

    /// <summary>Condition on the SearchText column of Components or Reels. The parameter comes from <see cref="Contains"/>.</summary>
    internal static string Matches(string alias, string parameter) =>
        $@"{alias}.SearchText LIKE TRANSLATE(UPPER({parameter} COLLATE Latin1_General_100_CI_AS), NCHAR(304) + NCHAR(305), N'II') COLLATE Latin1_General_100_BIN2 ESCAPE '\'";
}

internal static class SpreadsheetReader
{
    private const int Limit = 500;

    internal static List<string[]>? Read(IFormFile file, string[] columns)
    {
        if (file.Length is 0 or > 2097152) return null;
        List<string[]> rows;
        try
        {
            using var stream = file.OpenReadStream();
            rows = ReadRows(stream, Path.GetExtension(file.FileName).ToLowerInvariant(), columns.Length);
        }
        catch (Exception ex) when (ex is InvalidDataException or MalformedLineException or ArgumentException
            or FormatException or IOException or global::System.Xml.XmlException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            return null;
        }
        if (rows.Count is < 2 or > Limit + 1 || !rows[0].SequenceEqual(columns, StringComparer.OrdinalIgnoreCase))
            return null;

        for (var i = 1; i < rows.Count; i++) rows[i] = Array.ConvertAll(rows[i], Csv.Restore);
        return rows;
    }

    private static List<string[]> ReadRows(Stream stream, string extension, int width)
    {
        var rows = new List<string[]>();
        if (extension == ".csv")
        {
            using var parser = new TextFieldParser(stream, new UTF8Encoding(false, true));
            parser.SetDelimiters(",");
            while (!parser.EndOfData && rows.Count <= Limit + 1)
                rows.Add(parser.ReadFields() ?? throw new InvalidDataException());
            return rows;
        }
        if (extension != ".xlsx") throw new InvalidDataException();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, true))
        {
            if (archive.Entries.Count > 128 || archive.Entries.Sum(x => x.Length) > 8 * 1024 * 1024 ||
                archive.Entries.Any(x => x.FullName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException();
        }
        stream.Position = 0;
        using var workbook = new XLWorkbook(stream);
        if (workbook.Worksheets.Count != 1) throw new InvalidDataException();
        var sheet = workbook.Worksheet(1);
        var last = sheet.LastRowUsed()?.RowNumber() ?? 0;
        if (last > Limit + 1 || sheet.LastColumnUsed()?.ColumnNumber() != width) throw new InvalidDataException();
        for (var n = 1; n <= last; n++)
        {
            var fields = new string[width];
            for (var col = 0; col < fields.Length; col++)
            {
                var cell = sheet.Cell(n, col + 1);
                if (cell.HasFormula) throw new InvalidDataException();
                fields[col] = cell.Value.ToString(CultureInfo.InvariantCulture);
            }
            rows.Add(fields);
        }
        return rows;
    }
}
