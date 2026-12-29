using System.ComponentModel.DataAnnotations;

namespace Pmg.Application;

public sealed class EventEditorialQuery : EventQuery
{
    [RegularExpression("^(Draft|PendingReview|Published|Archived)$")] public string? Status { get; set; }
}
