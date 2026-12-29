using System.IO.Compression;
using System.Text;
using Pmg.Application;
using Pmg.Domain;
using Xunit;

namespace Pmg.UnitTests;

public sealed class DocumentTests
{
    private readonly DocumentFormats formats = new();

    [Fact]
    public void MetadataAndPermissions()
    {
        var input = new DocumentInput(" A ", " B ", Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal("A", input.Content().Title);
        Assert.Throws<DocumentError>(() => (input with { Summary = new string('a', 501) }).Content());
        Assert.Throws<DocumentError>(() => (input with { Title = "<b>" }).Content());
        Assert.Throws<DocumentError>(() => (input with { UploadedFileId = Guid.Empty }).Content());
        Assert.False(new DocumentActor("other", true, false).CanChange("author", DocumentAction.Edit));
        Assert.False(new DocumentActor("author", false, false).CanChange("author", DocumentAction.Publish));
        Assert.True(new DocumentActor("admin", true, true).CanChange("author", DocumentAction.Edit));
    }

    [Fact]
    public void LiveFileIsASnapshot()
    {
        var first = new DocumentInput("A", "B", Guid.NewGuid(), Guid.NewGuid()).Content();
        var doc = new SchoolDocument("writer", first);
        Assert.Throws<InvalidDocumentTransition>(() => doc.Apply(DocumentAction.Publish, "review"));
        doc.Apply(DocumentAction.Submit, "writer");
        doc.Apply(DocumentAction.Publish, "review");
        doc.Apply(DocumentAction.Draft, "writer");
        var change = doc.Apply(DocumentAction.Edit, "writer", first with { UploadedFileId = Guid.NewGuid() });
        Assert.Equal(doc.Working.UploadedFileId, change.FileId);
        Assert.Equal(first.UploadedFileId, doc.Live!.UploadedFileId);
        doc.Apply(DocumentAction.Archive, "review");
        Assert.Throws<InvalidDocumentTransition>(() => doc.Apply(DocumentAction.Draft, "writer"));
    }

    [Fact]
    public async Task NamesTypesAndLimits()
    {
        Assert.Equal("Тест.pdf", formats.CheckName("../dir\\Тест\r\n.PDF", "application/pdf"));
        Assert.Throws<DocumentError>(() => formats.CheckName("test.docm", "application/pdf"));
        Assert.Throws<DocumentError>(() => formats.CheckName("test.xlsx", "application/pdf"));
        Assert.Throws<DocumentError>(() => formats.CheckName("test.zip", "application/zip"));
        Assert.Throws<InvalidOperationException>(() => new DocumentFormats(DocumentFormats.Limit + 1));
        Assert.Throws<InvalidOperationException>(() => new DocumentFormats(100, "exe"));
        using var bad = new MemoryStream("MZ fake pdf"u8.ToArray());
        await Assert.ThrowsAsync<DocumentError>(() => formats.ValidateAsync(bad, "x.pdf", default));
        using var pdf = new MemoryStream("%PDF-1.4\n%%EOF"u8.ToArray());
        await formats.ValidateAsync(pdf, "x.pdf", default);
        await Assert.ThrowsAsync<DocumentError>(() => formats.ValidateAsync(pdf, "x.docx", default));
        pdf.Position = 0;
        var service = new DocumentTransfers(new(8), null!, null!);
        var error = await Assert.ThrowsAsync<DocumentError>(() =>
            service.UploadAsync(new("user", false, false), pdf, "x.pdf", "application/pdf", default));
        Assert.Equal(413, error.Status);
    }

    private static MemoryStream Package(bool word, string? extra = null, bool macro = false)
    {
        var data = new MemoryStream();
        using var zip = new ZipArchive(data, ZipArchiveMode.Create, true);
        void Add(string name, string text)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(Encoding.UTF8.GetBytes(text));
        }
        var part = word ? "word/document.xml" : "xl/workbook.xml";
        var type = word ? "wordprocessingml.document" : "spreadsheetml.sheet";
        var mime = macro ? "application/vnd.ms-word.document.macroEnabled.main+xml"
            : $"application/vnd.openxmlformats-officedocument.{type}.main+xml";
        Add("[Content_Types].xml", $"""
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Override PartName="/{part}" ContentType="{mime}"/>
            </Types>
            """);
        Add("_rels/.rels", $"""
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="{part}"/>
            </Relationships>
            """);
        const string sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        if (word) Add(part, """<document xmlns="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><body/></document>""");
        else
        {
            Add(part, $"<workbook xmlns='{sheet}'><sheets><sheet name='Test'/></sheets></workbook>");
            Add("xl/worksheets/sheet1.xml", $"<worksheet xmlns='{sheet}'><sheetData/></worksheet>");
        }
        if (extra != null) Add(extra, extra == "bomb" ? new string('a', 2000000) : "invalid");
        return data;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OfficePackageMustMatchExtension(bool word)
    {
        using var data = Package(word);
        await formats.ValidateAsync(data, word ? "a.docx" : "a.xlsx", default);
        await Assert.ThrowsAsync<DocumentError>(() => formats.ValidateAsync(data, word ? "a.xlsx" : "a.docx", default));
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("word/vbaProject.bin")]
    [InlineData("bomb")]
    [InlineData("word/document.xml")]
    [InlineData(null)]
    public async Task RejectUnsafeOfficeParts(string? part)
    {
        using var data = Package(true, part, part == null);
        await Assert.ThrowsAsync<DocumentError>(() => formats.ValidateAsync(data, "test.docx", default));
    }
}
