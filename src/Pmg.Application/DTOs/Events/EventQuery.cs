using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Pmg.Domain;

namespace Pmg.Application;

public class EventQuery
{
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
    [MaxLength(160), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string? Category { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }

    public EventWindow Validate()
    {
        DateTime? from = From == null ? null : EventRules.Instant(From);
        DateTime? to = To == null ? null : EventRules.Instant(To);
        if (from >= to || to - from > TimeSpan.FromDays(366))
            throw new EventError(400, "Expected from < to within 366 days.");
        var skip = ((long)Page - 1) * PageSize;
        if (Page < 1 || PageSize is < 1 or > 100 || skip > int.MaxValue)
            throw new EventError(400, "Invalid page.");
        return new(from, to, Category, Page, PageSize, (int)skip);
    }
}

public sealed record EventWindow(DateTime? From, DateTime? To, string? Category, int Page, int PageSize, int Skip)
{
    public Expression<Func<SchoolEvent, bool>> Overlaps(bool live) => live
        ? e => (To == null || e.Live!.Start < To) && (From == null || e.Live!.End > From)
        : e => (To == null || e.Working.Start < To) && (From == null || e.Working.End > From);
}
