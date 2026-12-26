namespace Pmg.Domain;

public sealed class NewsArticle
{
    private NewsArticle() { }

    public NewsArticle(string slug, string author, NewsContent content)
    {
        Slug = slug;
        AuthorId = EditorId = author;
        Working = content;
        CreatedAt = UpdatedAt = DateTime.UtcNow;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Slug { get; private set; } = null!;
    public string AuthorId { get; private set; } = null!;
    public string EditorId { get; private set; } = null!;
    public NewsContent Working { get; private set; } = null!;
    public NewsContent? Live { get; private set; }
    public NewsStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public DateTime? ArchivedAt { get; private set; }
    public Guid Version { get; private set; } = Guid.NewGuid();

    public NewsEvent Apply(NewsAction action, string actor, NewsContent? edit = null, string? comment = null)
    {
        var now = DateTime.UtcNow;
        switch (Status, action)
        {
            case (NewsStatus.Draft, NewsAction.Edit) when edit != null:
                Working = edit;
                EditorId = actor;
                break;
            case (NewsStatus.Draft, NewsAction.Submit):
                Status = NewsStatus.PendingReview;
                break;
            case (NewsStatus.PendingReview, NewsAction.Return) when !string.IsNullOrWhiteSpace(comment):
                Status = NewsStatus.Draft;
                break;
            case (NewsStatus.PendingReview, NewsAction.Publish):
                Live = Working with { };
                PublishedAt = now;
                Status = NewsStatus.Published;
                break;
            case (NewsStatus.Published, NewsAction.Draft):
                Status = NewsStatus.Draft;
                break;
            case (_, NewsAction.Archive) when Live != null && ArchivedAt == null:
                ArchivedAt = now;
                Status = NewsStatus.Archived;
                break;
            default:
                throw new InvalidNewsTransition();
        }

        UpdatedAt = now;
        Version = Guid.NewGuid();
        return new NewsEvent { ArticleId = Id, ActorId = actor, Action = action, At = now, Comment = comment };
    }
}
