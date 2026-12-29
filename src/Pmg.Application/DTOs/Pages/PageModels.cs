using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Pmg.Domain;

namespace Pmg.Application;

public sealed record PageInput(string Title, string Summary, string Text, string? SeoTitle = null,
    string? SeoDescription = null, Guid? ParentId = null, int Order = 0);
public sealed record EditPage(Guid Version, [Required] PageInput Content);
public sealed record ReturnPage(Guid Version, [Required, MaxLength(1000)] string Comment);
public sealed record PageResult<T>(T[] Items, int Page, int PageSize, int TotalCount);
public sealed record PageItem(Guid Id, string Slug, string Title, string Summary, Guid? ParentId, int Order);
public sealed record PageDetail(Guid Id, string Slug, string Title, string Summary, string Text,
    string? SeoTitle, string? SeoDescription, Guid? ParentId, string? ParentSlug, int Order);
public sealed record PageEditorialItem(Guid Id, string Slug, string Title, string Status, Guid Version);
public sealed record PageEditorialDetail(Guid Id, string Slug, string AuthorId, string EditorId, string Status,
    Guid Version, PageInput Content, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt,
    DateTime? ArchivedAt, string? ReturnComment);

public class PageQuery
{
    public Guid? Parent { get; set; }
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;

    public int Offset()
    {
        long offset = ((long)Page - 1) * PageSize;
        if (Page < 1 || PageSize is < 1 or > 100 || offset > int.MaxValue)
            throw new PageError(400, "Invalid page.");
        return (int)offset;
    }
}

public sealed class PageEditorialQuery : PageQuery
{
    [RegularExpression("^(Draft|PendingReview|Published|Archived)$")]
    public string? Status { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MenuItem(Guid Id, Guid? ParentId, Guid? PageId, string Label, [property: JsonRequired] int Order);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MenuDraft(Guid Version, [Required, MaxLength(100)] MenuItem[] Items);
public sealed record MenuNode(string Label, string? Slug, MenuNode[] Children);
