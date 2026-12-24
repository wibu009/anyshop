using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using AnyShop.Common.Domain;

namespace AnyShop.Common.Application.Spreadsheets;

/// <summary>
/// Reads the first sheet of a file that somebody made with Excel, Google Sheets, LibreOffice or another shop system: xlsx or
/// text with commas, semicolons or tabs. The file comes from outside, so everything has a limit.
/// </summary>
public static partial class SheetReader
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>A small zip file can unpack into terabytes.</summary>
    private const int MostBytes = 60_000_000;
    private const int MostColumns = 200;
    private const int MostCharacters = 10_000;

    /// <returns>The texts of all rows, also of empty ones, so the numbers of the lines are right. Null if this is no such file.</returns>
    /// <param name="mostRows">Reading stops one row later, so the caller can tell that there are more.</param>
    public static IReadOnlyList<IReadOnlyList<string>>? Read(byte[] file, int mostRows)
    {
        try
        {
            return file is [(byte)'P', (byte)'K', ..] ? ReadWorkbook(file, mostRows + 1) : ReadText(file, mostRows + 1);
        }
        catch (Exception e) when (e is InvalidDataException or XmlException or FormatException or OverflowException or DecoderFallbackException or ArgumentException or IOException)
        {
            return null;
        }
    }

    private static List<IReadOnlyList<string>>? ReadWorkbook(byte[] file, int mostRows)
    {
        using var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
        if (FindFirstSheet(zip) is not { } sheet)
        {
            return null;
        }

        var shared = ReadSharedTexts(zip);
        var rows = new List<IReadOnlyList<string>>();
        using var xml = Open(sheet);
        List<string>? row = null;
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "row")
            {
                // Empty rows are often left out, but people count them.
                var number = int.TryParse(xml.GetAttribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out var r) ? r : rows.Count + 1;
                while (rows.Count < number - 1 && rows.Count < mostRows)
                {
                    rows.Add([]);
                }

                if (rows.Count >= mostRows)
                {
                    break;
                }

                rows.Add(row = []);
            }
            else if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "c" && row is not null)
            {
                var column = ColumnOf(xml.GetAttribute("r")) ?? row.Count;
                var text = ReadCell(xml, shared);
                if (column >= MostColumns || text.Length == 0)
                {
                    continue;
                }

                while (row.Count <= column)
                {
                    row.Add("");
                }

                row[column] = text;
            }
        }

        return rows;
    }

    /// <summary>The first one that people see. Its file can have any name.</summary>
    private static ZipArchiveEntry? FindFirstSheet(ZipArchive zip)
    {
        if (zip.GetEntry("xl/workbook.xml") is not { } workbook || zip.GetEntry("xl/_rels/workbook.xml.rels") is not { } relations)
        {
            return null;
        }

        string? id = null;
        using (var xml = Open(workbook))
        {
            while (id is null && xml.Read())
            {
                if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "sheet" && xml.GetAttribute("state") is null or "visible")
                {
                    id = xml.GetAttribute("id", Relations);
                }
            }
        }

        using var links = Open(relations);
        while (links.Read())
        {
            if (links.NodeType == XmlNodeType.Element && links.LocalName == "Relationship" && links.GetAttribute("Id") == id && links.GetAttribute("Target") is { } target)
            {
                return zip.GetEntry(target.StartsWith('/') ? target[1..] : $"xl/{target}");
            }
        }

        return null;
    }

    private static List<string> ReadSharedTexts(ZipArchive zip)
    {
        var texts = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is not { } entry)
        {
            return texts;
        }

        using var xml = Open(entry);
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "si")
            {
                texts.Add(ReadTexts(xml));
            }
        }

        return texts;
    }

    /// <summary>One text can have parts with different fonts. How a Japanese text is pronounced is not a part of it.</summary>
    private static string ReadTexts(XmlReader xml)
    {
        if (xml.IsEmptyElement)
        {
            return "";
        }

        var text = new StringBuilder();
        var (depth, isSound) = (xml.Depth, false);
        while (xml.Read() && xml.Depth > depth)
        {
            if (xml.LocalName == "rPh")
            {
                isSound = xml.NodeType == XmlNodeType.Element && !xml.IsEmptyElement;
            }
            else if (!isSound && xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA && text.Length < MostCharacters)
            {
                text.Append(xml.Value);
            }
        }

        return Clean(Sign().Replace(text.ToString(), m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString()));
    }

    private static string ReadCell(XmlReader xml, List<string> shared)
    {
        var kind = xml.GetAttribute("t");
        if (xml.IsEmptyElement)
        {
            return "";
        }

        var (depth, value) = (xml.Depth, "");
        while (xml.Read() && xml.Depth > depth)
        {
            if (xml.NodeType == XmlNodeType.Element && xml.LocalName is "v" or "is")
            {
                value = ReadTexts(xml);
            }
        }

        return kind switch
        {
            "s" => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < shared.Count ? shared[index] : "",
            "b" => value == "1" ? "yes" : "no",
            "e" => "",
            "inlineStr" or "str" or "d" => value,
            // Excel saves 0.1 + 0.2 as 0.30000000000000004, and a long barcode as 8.935E+12.
            _ => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && Math.Abs(number) < 1e15
                ? DecimalText.Format(Math.Round((decimal)number, 10)) : value,
        };
    }

    private static int? ColumnOf(string? reference)
    {
        var column = 0;
        foreach (var letter in (reference ?? "").TakeWhile(char.IsAsciiLetterUpper).Take(3))
        {
            column = (column * 26) + letter - 'A' + 1;
        }

        return column == 0 ? null : column - 1;
    }

    private static XmlReader Open(ZipArchiveEntry entry) =>
        // Nothing in the file can make the server open another file or address.
        XmlReader.Create(new LimitedStream(entry.Open(), MostBytes), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true });

    private static List<IReadOnlyList<string>> ReadText(byte[] file, int mostRows)
    {
        var text = Decode(file);
        // Excel uses a semicolon where a comma separates decimals. The first line can be a title without any of them.
        var beginning = string.Concat(text.Split('\n', 11).Take(10));
        var separator = new[] { '\t', ';', ',' }.MaxBy(s => beginning.Count(c => c == s));
        var rows = new List<IReadOnlyList<string>>();
        var (row, cell, isQuoted) = (new List<string>(), new StringBuilder(), false);
        for (var i = 0; i < text.Length && rows.Count < mostRows; i++)
        {
            var c = text[i];
            if (isQuoted)
            {
                if (c != '"')
                {
                    cell.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append(text[++i]);
                }
                else
                {
                    isQuoted = false;
                }
            }
            else if (c == '"' && cell.Length == 0)
            {
                isQuoted = true;
            }
            else if (c == separator)
            {
                EndCell();
            }
            else if (c == '\n')
            {
                EndCell();
                rows.Add(row);
                row = [];
            }
            else if (c != '\r')
            {
                cell.Append(c);
            }
        }

        if (rows.Count < mostRows && (cell.Length > 0 || row.Count > 0))
        {
            EndCell();
            rows.Add(row);
        }

        return rows;

        void EndCell()
        {
            if (row.Count < MostColumns)
            {
                row.Add(Clean(cell.ToString(0, Math.Min(cell.Length, MostCharacters))));
            }

            cell.Clear();
        }
    }

    /// <summary>Refuses other encodings instead of saving names with wrong letters.</summary>
    private static string Decode(byte[] file) => file switch
    {
        [0xEF, 0xBB, 0xBF, ..] => new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(file, 3, file.Length - 3),
        [0xFF, 0xFE, ..] => new UnicodeEncoding(false, false, throwOnInvalidBytes: true).GetString(file, 2, file.Length - 2),
        [0xFE, 0xFF, ..] => new UnicodeEncoding(true, false, throwOnInvalidBytes: true).GetString(file, 2, file.Length - 2),
        _ => new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(file),
    };

    /// <summary>No database can save these signs, and nobody typed them.</summary>
    private static string Clean(string text) => text.Replace("\0", "", StringComparison.Ordinal).Replace('\u00A0', ' ').Trim();

    [GeneratedRegex("_x([0-9A-Fa-f]{4})_")]
    private static partial Regex Sign();

    /// <summary>Stops when more comes out of the zip file than any real one has.</summary>
    private sealed class LimitedStream(Stream inner, long most) : Stream
    {
        private long _left = most;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            _left -= read;
            return _left >= 0 ? read : throw new InvalidDataException("The file is too large.");
        }

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
