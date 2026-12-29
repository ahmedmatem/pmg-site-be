using System.ComponentModel.DataAnnotations;
using Pmg.Domain;

namespace Pmg.Application;

public sealed record DocumentInput([Required, MaxLength(200)] string Title, [Required, MaxLength(500)] string Summary,
    Guid CategoryId, Guid UploadedFileId, DateOnly? DocumentDate = null)
{
    public DocumentContent Content()
    {
        if (Title is null or { Length: > 200 } || Summary is null or { Length: > 500 } || CategoryId == Guid.Empty || UploadedFileId == Guid.Empty)
            throw new DocumentError(400, "Invalid document metadata.");
        return new(DocumentRules.Plain(Title), DocumentRules.Plain(Summary), CategoryId, DocumentDate, UploadedFileId);
    }
}

public sealed record EditDocument(Guid Version, [Required] DocumentInput Content);
public sealed record ReturnDocument(Guid Version, [Required, MaxLength(1000)] string Comment);
public sealed record DocumentPage<T>(T[] Items, int Page, int PageSize, int TotalCount);
public sealed record DocumentItem(Guid Id, string Title, string Summary, string Category, DateOnly? DocumentDate,
    DateTime PublishedAt, string Name, string ContentType, long Size);
public sealed record UploadedDocument(Guid Id, string Name, string ContentType, long Size);
public sealed record DocumentEditorialItem(Guid Id, string Title, string Status, Guid Version);
public sealed record DocumentEditorialDetail(Guid Id, string AuthorId, string EditorId, string Status, Guid Version,
    DocumentInput Content, UploadedDocument File, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt,
    DateTime? ArchivedAt, string? ReturnComment);

public class DocumentQuery
{
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
    [MaxLength(160), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string? Category { get; set; }
    [MaxLength(120)] public string? Search { get; set; }
    public int Skip => (Page - 1) * PageSize;

    public DocumentQuery Validate()
    {
        if (Page < 1 || PageSize is < 1 or > 100 || ((long)Page - 1) * PageSize > int.MaxValue ||
            Search?.Length > 120 || Search?.Contains('\0') == true)
            throw new DocumentError(400, "Invalid page or search.");
        return this;
    }
}

public sealed class DocumentEditorialQuery : DocumentQuery
{
    [RegularExpression("^(Draft|PendingReview|Published|Archived)$")] public string? Status { get; set; }
}
