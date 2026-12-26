using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Pmg.Domain;

namespace Pmg.Application;

public sealed class NewsError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public static class NewsRules
{
    private const string Cyrillic = "абвгдежзийклмнопрстуфхцчшщъьюяѝ";
    private static readonly string[] Latin = "a b v g d e zh z i y k l m n o p r s t u f h ts ch sh sht a y yu ya i".Split();

    public static string Slug(string title)
    {
        var result = new StringBuilder();
        foreach (var ch in title.ToLowerInvariant())
        {
            var index = Cyrillic.IndexOf(ch);
            if (index >= 0) result.Append(Latin[index]);
            else result.Append(char.IsAsciiLetterOrDigit(ch) ? ch : '-');
        }
        var slug = Regex.Replace(result.ToString(), "-+", "-").Trim('-');
        if (slug.Length > 140) slug = slug[..140].TrimEnd('-');
        return slug switch { "" => "news", "categories" or "images" => slug + "-news", _ => slug };
    }

    public static string Plain(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['<', '>', '\0']) >= 0)
            throw new NewsError(400, "Provide nonempty plain text without markup.");
        return value.Trim();
    }
}

public sealed record NewsActor(string Id, bool Reviews, bool Admin)
{
    public static NewsActor From(ClaimsPrincipal user) => new(user.FindFirst(ClaimTypes.NameIdentifier)!.Value,
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Publisher), user.IsInRole(Roles.Admin));
}

public class NewsQuery
{
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
    [MaxLength(160), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string? Category { get; set; }
    [MaxLength(120)] public string? Search { get; set; }

    public int Offset()
    {
        var offset = (long)(Page - 1) * PageSize;
        if (offset > int.MaxValue || Search?.Contains('\0') == true)
            throw new NewsError(400, "Invalid page or search.");
        return (int)offset;
    }
}

public sealed class EditorialQuery : NewsQuery
{
    [RegularExpression("^(Draft|PendingReview|Published|Archived)$")] public string? Status { get; set; }
}

public sealed record NewsInput([Required, MaxLength(200)] string Title, [Required, MaxLength(500)] string Summary,
    [Required, MaxLength(50000)] string Text, Guid CategoryId, Guid? CoverId = null, [MaxLength(200)] string? Alt = null)
{
    public NewsContent Content()
    {
        if (CoverId.HasValue != !string.IsNullOrWhiteSpace(Alt))
            throw new NewsError(400, "A cover requires alternative text.");
        return new(NewsRules.Plain(Title), NewsRules.Plain(Summary), NewsRules.Plain(Text), CategoryId,
            CoverId, CoverId.HasValue ? NewsRules.Plain(Alt!) : null);
    }
}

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

public interface INewsImages
{
    Task<ImageInfo> SaveAsync(Stream input, CancellationToken ct);
    Stream Open(Guid id);
    void Remove(Guid id);
}

public interface INewsService
{
    Task<NewsPage<NewsItem>> ListAsync(NewsQuery query, CancellationToken ct);
    Task<NewsDetail> DetailAsync(string slug, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<CategoryDto> CategoryAsync(Guid? id, CategoryInput input, CancellationToken ct);
    Task<NewsPage<EditorialItem>> DeskAsync(NewsActor actor, EditorialQuery query, CancellationToken ct);
    Task<EditorialDetail> ReadAsync(NewsActor actor, Guid id, CancellationToken ct);
    Task<EditorialDetail> CreateAsync(NewsActor actor, NewsInput input, CancellationToken ct);
    Task ChangeAsync(NewsActor actor, Guid id, Guid version, NewsAction action, CancellationToken ct,
        NewsInput? input = null, string? comment = null);
    Task<ImageInfo> UploadAsync(NewsActor actor, Stream stream, CancellationToken ct);
    Task<Stream> OpenAsync(NewsActor? actor, Guid id, CancellationToken ct);
}
