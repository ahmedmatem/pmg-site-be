using System.IO.Compression;
using System.Xml;

namespace Pmg.Application;

public sealed class DocumentFormats
{
    public const int Limit = 20 * 1024 * 1024;
    private const int ExpandedLimit = 64 * 1024 * 1024;
    private const string Office = "application/vnd.openxmlformats-officedocument.";
    private static readonly Dictionary<string, string> Types = new()
    {
        ["pdf"] = "application/pdf",
        ["docx"] = Office + "wordprocessingml.document",
        ["xlsx"] = Office + "spreadsheetml.sheet"
    };
    public int MaxBytes { get; }
    private readonly string[] allowed;

    public DocumentFormats(int maxBytes = Limit, string formats = "pdf,docx,xlsx")
    {
        allowed = formats.ToLowerInvariant().Split(',', StringSplitOptions.TrimEntries);
        if (maxBytes is < 1 or > Limit || allowed.Any(x => !Types.ContainsKey(x)))
            throw new InvalidOperationException("Invalid Documents configuration.");
        MaxBytes = maxBytes;
    }

    private static DocumentError Invalid() => new(400, "Invalid or unsupported document.");

    public string CheckName(string name, string mime)
    {
        var leaf = name.Replace('\\', '/').Split('/')[^1].Trim();
        var extension = Path.GetExtension(leaf).TrimStart('.').ToLowerInvariant();
        if (!allowed.Contains(extension) || !Types[extension].Equals(mime, StringComparison.OrdinalIgnoreCase))
            throw Invalid();
        var stem = new string(Path.GetFileNameWithoutExtension(leaf)
            .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ').Take(170).ToArray()).Trim();
        return (stem.Length == 0 ? "document" : stem) + "." + extension;
    }

    public async Task ValidateAsync(MemoryStream data, string name, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (data.Length > MaxBytes) throw new DocumentError(413, "File too large.");
        data.Position = 0;
        var header = new byte[8];
        if (data.Read(header) != header.Length) throw Invalid();
        if (name.EndsWith(".pdf", StringComparison.Ordinal))
        {
            if (!header.AsSpan().StartsWith("%PDF-"u8) || header[5] is not (49 or 50) ||
                header[6] != '.' || !char.IsAsciiDigit((char)header[7])) throw Invalid();
            data.Position = Math.Max(0, data.Length - 1024);
            var tail = new byte[data.Length - data.Position];
            data.ReadExactly(tail);
            if (tail.AsSpan().IndexOf("%%EOF"u8) < 0) throw Invalid();
            return;
        }
        if (!header.AsSpan().StartsWith("PK\x03\x04"u8)) throw Invalid();
        data.Position = 0;
        try
        {
            CheckDirectory(data);
            using var zip = new ZipArchive(data, ZipArchiveMode.Read, true);
            await PackageAsync(zip, name.EndsWith(".docx", StringComparison.Ordinal), ct);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or XmlException or NotSupportedException or ArgumentException)
        {
            throw Invalid();
        }
    }

    // Check the ordinary single-volume ZIP directory before allocating ZipArchive entries.
    private static void CheckDirectory(MemoryStream data)
    {
        if (data.Length < 22) throw Invalid();
        using var reader = new BinaryReader(data, System.Text.Encoding.UTF8, true);
        var end = data.Length - 22;
        data.Position = end;
        if (reader.ReadUInt32() != 0x06054b50 || reader.ReadUInt32() != 0) throw Invalid();
        var count = reader.ReadUInt16();
        if (count > 1024 || reader.ReadUInt16() != count) throw Invalid();
        long length = reader.ReadUInt32();
        var start = reader.ReadUInt32();
        if (length + start != end || length > 2 * 1024 * 1024 || reader.ReadUInt16() != 0) throw Invalid();
        data.Position = start;
        for (var i = 0; i < count; i++)
        {
            if (data.Position + 46 > end || reader.ReadUInt32() != 0x02014b50) throw Invalid();
            data.Position += 24;
            var size = reader.ReadUInt16() + reader.ReadUInt16() + reader.ReadUInt16();
            data.Position += 12 + size;
        }
        if (data.Position != end) throw Invalid();
        data.Position = 0;
    }

    private static bool Macro(string value) =>
        value.Contains("vba", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("macro", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("activeX", StringComparison.OrdinalIgnoreCase);

    private static async Task PackageAsync(ZipArchive zip, bool word, CancellationToken ct)
    {
        if (zip.Entries.Count > 1024) throw Invalid();
        var main = word ? "word/document.xml" : "xl/workbook.xml";
        var expected = Types[word ? "docx" : "xlsx"] + ".main+xml";
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var declared = false;
        var linked = false;
        var root = false;
        var sheet = false;
        var content = false;
        var remaining = ExpandedLimit;
        var block = new byte[65536];
        foreach (var entry in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var path = entry.FullName;
            if (path.Length is 0 or > 512 || path.StartsWith('/') || path.IndexOfAny(['\\', ':', '%']) >= 0 ||
                path.Any(char.IsControl) || path.Split('/').Any(s => s is ".." or ".") || !names.Add(path) ||
                Macro(path) || path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ||
                entry.Length > remaining || entry.Length > 1024 * 1024 && entry.Length > 200 * entry.CompressedLength)
                throw Invalid();
            var worksheet = !word && path.StartsWith("xl/worksheets/", StringComparison.Ordinal) && path.EndsWith(".xml", StringComparison.Ordinal);
            var manifest = path == "[Content_Types].xml";
            var relations = path.EndsWith(".rels", StringComparison.OrdinalIgnoreCase);
            var inspect = manifest || relations || path == main || worksheet;
            if ((manifest || relations) && entry.Length > 1024 * 1024) throw Invalid();
            using var part = inspect ? new MemoryStream((int)entry.Length) : null;
            await using var stream = entry.Open();
            int read;
            long actual = 0;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                actual += read;
                remaining -= read;
                if (remaining < 0 || actual > entry.Length) throw Invalid();
                part?.Write(block, 0, read);
            }
            if (actual != entry.Length) throw Invalid();
            if (part == null) continue;
            part.Position = 0;
            using var xml = XmlReader.Create(part, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = ExpandedLimit
            });
            while (xml.Read())
            {
                ct.ThrowIfCancellationRequested();
                if (xml.Depth > 128) throw Invalid();
                if (xml.NodeType != XmlNodeType.Element) continue;
                if (manifest || relations)
                {
                    var ns = manifest ? "content-types" : "relationships";
                    if (xml.NamespaceURI != $"http://schemas.openxmlformats.org/package/2006/{ns}") throw Invalid();
                    if (xml.Depth == 0 && xml.LocalName != (manifest ? "Types" : "Relationships")) throw Invalid();
                    if (Macro(xml.GetAttribute("ContentType") ?? "") || Macro(xml.GetAttribute("Type") ?? ""))
                        throw Invalid();
                    if (manifest && xml.LocalName == "Override" && xml.GetAttribute("PartName") == "/" + main)
                    {
                        if (xml.GetAttribute("ContentType") != expected || declared) throw Invalid();
                        declared = true;
                    }
                    if (path == "_rels/.rels" && xml.LocalName == "Relationship" &&
                        xml.GetAttribute("Type") == "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument")
                    {
                        if (linked || xml.GetAttribute("Target")?.TrimStart('/') != main || xml.GetAttribute("TargetMode") == "External")
                            throw Invalid();
                        linked = true;
                    }
                }
                else if (xml.Depth == 0)
                {
                    var ns = word ? "wordprocessingml" : "spreadsheetml";
                    if (xml.NamespaceURI != $"http://schemas.openxmlformats.org/{ns}/2006/main") throw Invalid();
                    if (worksheet) sheet |= xml.LocalName == "worksheet";
                    else root = xml.LocalName == (word ? "document" : "workbook");
                }
                else if (path == main && xml.LocalName == (word ? "body" : "sheet")) content = true;
            }
        }
        if (!declared || !linked || !content || !root || !word && !sheet) throw Invalid();
    }
}
