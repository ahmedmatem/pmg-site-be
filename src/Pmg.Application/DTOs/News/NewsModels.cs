using System.ComponentModel.DataAnnotations;

namespace Pmg.Application;

public sealed record CategoryInput([Required, MaxLength(80)] string Name, bool IsActive = true);

public sealed record CategoryDto(Guid Id, string Name, string Slug, bool IsActive);

public sealed record EditNews(Guid Version, [Required] NewsInput Content);

public sealed record VersionInput(Guid Version);

public sealed record ReturnNews(Guid Version, [Required, MaxLength(1000)] string Comment);

public sealed record NewsPage<T>(T[] Items, int Page, int PageSize, int TotalCount);

public sealed record NewsItem(Guid Id, string Slug, string Title, string Summary, string Category,
    DateTime PublishedAt, string? CoverUrl, string? Alt);

public sealed record NewsDetail(Guid Id, string Slug, string Title, string Summary, string Category,
    DateTime PublishedAt, string? CoverUrl, string? Alt, string Text);

public sealed record EditorialItem(Guid Id, string Slug, string Title, string Status, Guid Version, DateTime UpdatedAt);

public sealed record EditorialDetail(Guid Id, string Slug, string AuthorId, string EditorId, string Status,
    Guid Version, NewsInput Content, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt,
    DateTime? ArchivedAt, string? ReturnComment);

public sealed record ImageInfo(Guid Id, int Width, int Height, long Bytes);
