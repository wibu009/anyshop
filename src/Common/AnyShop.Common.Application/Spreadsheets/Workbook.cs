using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace AnyShop.Common.Application.Spreadsheets;

/// <summary>Writes a file for Excel and every other spreadsheet. Only what the shop needs: texts, numbers, bold rows and widths.</summary>
public static partial class Workbook
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Packages = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>What a spreadsheet can hold.</summary>
    public const int MostRows = 1_048_576;
    private const int MostCharacters = 32_767;

    public sealed record Sheet(string Name, IReadOnlyList<Row> Rows);

    /// <param name="Style">0 is normal, 1 is bold.</param>
    public sealed record Row(IReadOnlyList<Cell> Cells, int Style = 0);

    public static byte[] Write(IReadOnlyList<Sheet> sheets)
    {
        var names = Name(sheets);
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            Part(zip, "[Content_Types].xml", xml =>
            {
                xml.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
                foreach (var (extension, type) in new[] { ("rels", "application/vnd.openxmlformats-package.relationships+xml"), ("xml", "application/xml") })
                {
                    Element(xml, "Default", ("Extension", extension), ("ContentType", type));
                }

                Element(xml, "Override", ("PartName", "/xl/workbook.xml"), ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"));
                Element(xml, "Override", ("PartName", "/xl/styles.xml"), ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"));
                for (var i = 1; i <= sheets.Count; i++)
                {
                    Element(xml, "Override", ("PartName", $"/xl/worksheets/sheet{i}.xml"), ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"));
                }
            });
            Part(zip, "_rels/.rels", xml =>
            {
                xml.WriteStartElement("Relationships", Packages);
                Element(xml, "Relationship", ("Id", "rId1"), ("Type", $"{Relations}/officeDocument"), ("Target", "xl/workbook.xml"));
            });
            Part(zip, "xl/_rels/workbook.xml.rels", xml =>
            {
                xml.WriteStartElement("Relationships", Packages);
                for (var i = 1; i <= sheets.Count; i++)
                {
                    Element(xml, "Relationship", ("Id", $"rId{i}"), ("Type", $"{Relations}/worksheet"), ("Target", $"worksheets/sheet{i}.xml"));
                }

                Element(xml, "Relationship", ("Id", $"rId{sheets.Count + 1}"), ("Type", $"{Relations}/styles"), ("Target", "styles.xml"));
            });
            Part(zip, "xl/workbook.xml", xml =>
            {
                xml.WriteStartElement("workbook", Main);
                xml.WriteAttributeString("xmlns", "r", null, Relations);
                xml.WriteStartElement("sheets", Main);
                foreach (var (i, name) in names.Index())
                {
                    xml.WriteStartElement("sheet", Main);
                    xml.WriteAttributeString("name", name);
                    xml.WriteAttributeString("sheetId", (i + 1).ToString(CultureInfo.InvariantCulture));
                    xml.WriteAttributeString("r", "id", Relations, $"rId{i + 1}");
                    xml.WriteEndElement();
                }
            });
            // Styles: 0 text, 1 number, 2 bold text, 3 bold number.
            Part(zip, "xl/styles.xml", xml => xml.WriteRaw($"""
                <styleSheet xmlns="{Main}"><numFmts count="1"><numFmt numFmtId="164" formatCode="#,##0.######"/></numFmts><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs><cellXfs count="4"><xf applyAlignment="1"><alignment vertical="top"/></xf><xf numFmtId="164" applyNumberFormat="1"/><xf fontId="1" applyFont="1"/><xf numFmtId="164" fontId="1" applyNumberFormat="1" applyFont="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>
                """.Trim()));
            foreach (var (i, sheet) in sheets.Index())
            {
                Part(zip, $"xl/worksheets/sheet{i + 1}.xml", xml => WriteSheet(xml, sheet));
            }
        }

        return file.ToArray();
    }

    private static void WriteSheet(XmlWriter xml, Sheet sheet)
    {
        xml.WriteStartElement("worksheet", Main);
        var columns = sheet.Rows.Max(r => r.Cells.Count);
        xml.WriteStartElement("cols", Main);
        for (var c = 0; c < columns; c++)
        {
            // Rows with one cell are sentences, which may run over the next columns.
            var longest = sheet.Rows.Where(r => r.Cells.Count > 1 && r.Cells.Count > c).Take(500).Select(r => r.Cells[c].Text?.Length ?? r.Cells[c].Number?.ToString("#,##0.##", CultureInfo.InvariantCulture).Length ?? 0).DefaultIfEmpty(10).Max();
            Element(xml, "col", ("min", $"{c + 1}"), ("max", $"{c + 1}"), ("width", $"{Math.Clamp(longest + 3, 8, 50)}"), ("customWidth", "1"));
        }

        xml.WriteEndElement();
        xml.WriteStartElement("sheetData", Main);
        foreach (var (r, row) in sheet.Rows.Index())
        {
            xml.WriteStartElement("row", Main);
            xml.WriteAttributeString("r", $"{r + 1}");
            foreach (var (c, cell) in row.Cells.Index())
            {
                if (cell == Cell.Empty || cell is { Text: null, Number: null })
                {
                    continue;
                }

                xml.WriteStartElement("c", Main);
                xml.WriteAttributeString("r", $"{Letters(c)}{r + 1}");
                xml.WriteAttributeString("s", $"{(row.Style * 2) + (cell.Number is null ? 0 : 1)}");
                if (cell.Number is { } number)
                {
                    xml.WriteElementString("v", Main, number.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    // A text stays a text: no spreadsheet calculates it, even if it looks like a formula.
                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is", Main);
                    xml.WriteStartElement("t", Main);
                    xml.WriteAttributeString("xml", "space", null, "preserve");
                    xml.WriteString(Cut(Escape(Clean(cell.Text!)), MostCharacters));
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }

                xml.WriteEndElement();
            }

            xml.WriteEndElement();
        }

        xml.WriteEndElement();
    }

    /// <summary>Excel allows 31 characters, no name twice and some signs not at all.</summary>
    private static List<string> Name(IReadOnlyList<Sheet> sheets)
    {
        var names = new List<string>();
        foreach (var sheet in sheets)
        {
            var plain = new string([.. Clean(sheet.Name).Select(c => "[]:*?/\\'".Contains(c) ? ' ' : c)]).Trim();
            var name = Cut(plain.Length == 0 ? "Sheet" : plain.Equals("History", StringComparison.OrdinalIgnoreCase) ? $"{plain} 1" : plain, 31);
            for (var n = 2; names.Contains(name, StringComparer.OrdinalIgnoreCase); n++)
            {
                name = $"{Cut(plain, 28)} {n}";
            }

            names.Add(name);
        }

        return names;
    }

    private static string Cut(string text, int most) => text.Length <= most ? text : text[..(char.IsHighSurrogate(text[most - 1]) ? most - 1 : most)].TrimEnd();

    /// <summary>Signs that XML does not allow.</summary>
    private static string Clean(string text) => string.Concat(text.EnumerateRunes().Where(r => r.Value is 0x9 or 0xA or 0xD or (>= 0x20 and not (0xFFFE or 0xFFFF)) && r != Rune.ReplacementChar).Select(r => r.ToString()));

    /// <summary>A spreadsheet reads <c>_x0041_</c> as the sign with this number.</summary>
    private static string Escape(string text) => HexSign().Replace(text, "_x005F_");

    [GeneratedRegex("_(?=x[0-9A-Fa-f]{4}_)")]
    private static partial Regex HexSign();

    private static string Letters(int column) => column < 26 ? $"{(char)('A' + column)}" : $"{Letters((column / 26) - 1)}{(char)('A' + (column % 26))}";

    private static void Part(ZipArchive zip, string name, Action<XmlWriter> write)
    {
        using var stream = zip.CreateEntry(name).Open();
        using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
        xml.WriteStartDocument(standalone: true);
        write(xml);
    }

    private static void Element(XmlWriter xml, string name, params (string Name, string Value)[] attributes)
    {
        // In the namespace of the element around it.
        xml.WriteStartElement(name);
        foreach (var (key, value) in attributes)
        {
            xml.WriteAttributeString(key, value);
        }

        xml.WriteEndElement();
    }
}

/// <summary>A text or a number, never both.</summary>
public sealed record Cell(string? Text, decimal? Number)
{
    public static readonly Cell Empty = new(null, null);
}
