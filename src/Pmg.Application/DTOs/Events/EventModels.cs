using System.ComponentModel.DataAnnotations;
using Pmg.Domain;

namespace Pmg.Application;

public sealed record EventInput([Required, MaxLength(200)] string Title, [Required, MaxLength(500)] string Summary,
    [Required, MaxLength(50000)] string Text, Guid CategoryId, [Required, MaxLength(200)] string Location,
    [Required] string Start, [Required] string End)
{
    public EventContent Content()
    {
        var start = EventRules.Instant(Start);
        var end = EventRules.Instant(End);
        if (end <= start) throw new EventError(400, "End must be after start.");
        return new(EventRules.Plain(Title), EventRules.Plain(Summary), EventRules.Plain(Text), CategoryId,
            EventRules.Plain(Location), start, end);
    }
}

public sealed record EditEvent(Guid Version, [Required] EventInput Content);
public sealed record ReturnEvent(Guid Version, [Required, MaxLength(1000)] string Comment);
public sealed record EventPage<T>(T[] Items, int Page, int PageSize, int TotalCount);
public sealed record EventItem(Guid Id, string Title, string Summary, string Category, string Location,
    DateTime Start, DateTime End);
public sealed record EventDetail(Guid Id, string Title, string Summary, string Category, string Location,
    DateTime Start, DateTime End, string Text);
public sealed record EventEditorialItem(Guid Id, string Title, string Status, Guid Version, DateTime Start, DateTime End);
public sealed record EventEditorialDetail(Guid Id, string AuthorId, string EditorId, string Status, Guid Version,
    EventInput Content, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt, DateTime? ArchivedAt,
    string? ReturnComment);
