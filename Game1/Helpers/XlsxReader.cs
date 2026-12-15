using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Game1.Helpers;

/// <summary>
/// Minimal reader of the first worksheet of an .xlsx file (Office Open XML is a zip of XML parts), enough for
/// the user / faculty import: shared strings, inline strings, numbers, booleans. Returns the sheet as CSV text
/// (comma-separated, quoted where needed) so the browser can check it exactly like an uploaded CSV.
/// </summary>
public static class XlsxReader
{
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static string FirstSheetAsCsv(Stream xlsx, int maxRows = 6000)
    {
        using var zip = new ZipArchive(xlsx, ZipArchiveMode.Read);
        var shared = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is { } ss)
            using (var s = ss.Open())
                shared = XDocument.Load(s).Root!.Elements(S + "si").Select(si => string.Concat(si.Descendants(S + "t").Select(t => t.Value))).ToList();

        var sheetPath = FirstSheetPath(zip) ?? "xl/worksheets/sheet1.xml";
        var entry = zip.GetEntry(sheetPath) ?? throw new InvalidDataException("no worksheet");
        XDocument sheet;
        using (var s = entry.Open()) sheet = XDocument.Load(s);

        var sb = new StringBuilder();
        var rows = 0;
        foreach (var row in sheet.Descendants(S + "row"))
        {
            if (++rows > maxRows) break;
            var cells = new SortedDictionary<int, string>();
            foreach (var c in row.Elements(S + "c"))
            {
                var col = ColumnIndex((string?)c.Attribute("r") ?? "");
                if (col < 0) col = cells.Count == 0 ? 0 : cells.Keys.Max() + 1;
                var type = (string?)c.Attribute("t");
                var v = c.Element(S + "v")?.Value;
                var text = type switch
                {
                    "s" when int.TryParse(v, out var i) && i >= 0 && i < shared.Count => shared[i],
                    "inlineStr" => string.Concat(c.Descendants(S + "t").Select(t => t.Value)),
                    "b" => v == "1" ? "TRUE" : "FALSE",
                    _ => v ?? "",
                };
                cells[col] = text;
            }
            if (cells.Count == 0) continue;
            var width = cells.Keys.Max() + 1;
            sb.AppendLine(string.Join(",", Enumerable.Range(0, width).Select(i => Quote(cells.GetValueOrDefault(i, "")))));
        }
        return sb.ToString();
    }

    private static string? FirstSheetPath(ZipArchive zip)
    {
        var wb = zip.GetEntry("xl/workbook.xml");
        var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
        if (wb == null || rels == null) return null;
        string? rid;
        using (var s = wb.Open()) rid = (string?)XDocument.Load(s).Descendants(S + "sheet").FirstOrDefault()?.Attribute(R + "id");
        if (rid == null) return null;
        using var r = rels.Open();
        var target = (string?)XDocument.Load(r).Root!.Elements(Pkg + "Relationship").FirstOrDefault(x => (string?)x.Attribute("Id") == rid)?.Attribute("Target");
        if (target == null) return null;
        target = target.TrimStart('/');
        return target.StartsWith("xl/") ? target : "xl/" + target;
    }

    /// <summary>"C12" → 2 (zero-based column).</summary>
    public static int ColumnIndex(string reference)
    {
        var n = 0; var any = false;
        foreach (var ch in reference)
        {
            if (ch is >= 'A' and <= 'Z') { n = n * 26 + (ch - 'A' + 1); any = true; }
            else break;
        }
        return any ? n - 1 : -1;
    }

    public static string Quote(string v) =>
        v.IndexOfAny([',', '"', '\n', '\r', ';']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
}
