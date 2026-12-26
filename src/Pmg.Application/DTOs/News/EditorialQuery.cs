using System.ComponentModel.DataAnnotations;

namespace Pmg.Application;

public sealed class EditorialQuery : NewsQuery
{
    [RegularExpression("^(Draft|PendingReview|Published|Archived)$")] public string? Status { get; set; }
}
