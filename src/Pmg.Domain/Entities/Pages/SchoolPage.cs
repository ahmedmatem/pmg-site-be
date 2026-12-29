namespace Pmg.Domain;

public sealed class SchoolPage
{
    private SchoolPage() { }

    public SchoolPage(string slug, string author, PageContent content)
    {
        Slug = slug;
        AuthorId = EditorId = author;
        Working = content;
        CreatedAt = UpdatedAt = DateTime.UtcNow;
    }

    public string Slug { get; private set; } = null!;
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string AuthorId { get; private set; } = null!;
    public string EditorId { get; private set; } = null!;
    public PageContent Working { get; private set; } = null!;
    public PageContent? Live { get; private set; }
    public PageStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public DateTime? ArchivedAt { get; private set; }
    public Guid Version { get; private set; } = Guid.NewGuid();

    public PageChange Apply(PageAction action, string actor, PageContent? edit = null, string? comment = null)
    {
        var now = DateTime.UtcNow;
        switch (Status, action)
        {
            case (PageStatus.Draft, PageAction.Edit) when edit != null:
                Working = edit;
                EditorId = actor;
                break;
            case (PageStatus.Draft, PageAction.Submit):
                Status = PageStatus.PendingReview;
                break;
            case (PageStatus.PendingReview, PageAction.Return) when !string.IsNullOrWhiteSpace(comment):
                Status = PageStatus.Draft;
                break;
            case (PageStatus.PendingReview, PageAction.Publish):
                Live = Working with { };
                PublishedAt = now;
                Status = PageStatus.Published;
                break;
            case (PageStatus.Published, PageAction.Draft):
                Status = PageStatus.Draft;
                break;
            case (_, PageAction.Archive) when Live != null && ArchivedAt == null:
                ArchivedAt = now;
                Status = PageStatus.Archived;
                break;
            default:
                throw new InvalidPageTransition();
        }

        UpdatedAt = now;
        Version = Guid.NewGuid();
        return new PageChange { PageId = Id, ActorId = actor, Action = action, At = now, Comment = comment };
    }
}
