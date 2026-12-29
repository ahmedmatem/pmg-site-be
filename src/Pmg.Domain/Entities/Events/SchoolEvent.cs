namespace Pmg.Domain;

public sealed class SchoolEvent
{
    private SchoolEvent() { }

    public SchoolEvent(string author, EventContent content)
    {
        AuthorId = EditorId = author;
        Working = content;
        CreatedAt = UpdatedAt = DateTime.UtcNow;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string AuthorId { get; private set; } = null!;
    public string EditorId { get; private set; } = null!;
    public EventContent Working { get; private set; } = null!;
    public EventContent? Live { get; private set; }
    public EventStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public DateTime? ArchivedAt { get; private set; }
    public Guid Version { get; private set; } = Guid.NewGuid();

    public EventChange Apply(EventAction action, string actor, EventContent? edit = null, string? comment = null)
    {
        var now = DateTime.UtcNow;
        switch (Status, action)
        {
            case (EventStatus.Draft, EventAction.Edit) when edit != null:
                Working = edit;
                EditorId = actor;
                break;
            case (EventStatus.Draft, EventAction.Submit):
                Status = EventStatus.PendingReview;
                break;
            case (EventStatus.PendingReview, EventAction.Return) when !string.IsNullOrWhiteSpace(comment):
                Status = EventStatus.Draft;
                break;
            case (EventStatus.PendingReview, EventAction.Publish):
                Live = Working with { };
                PublishedAt = now;
                Status = EventStatus.Published;
                break;
            case (EventStatus.Published, EventAction.Draft):
                Status = EventStatus.Draft;
                break;
            case (_, EventAction.Archive) when Live != null && ArchivedAt == null:
                ArchivedAt = now;
                Status = EventStatus.Archived;
                break;
            default:
                throw new InvalidEventTransition();
        }

        UpdatedAt = now;
        Version = Guid.NewGuid();
        return new EventChange { EventId = Id, ActorId = actor, Action = action, At = now, Comment = comment };
    }
}
