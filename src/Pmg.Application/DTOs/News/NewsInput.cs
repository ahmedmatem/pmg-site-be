using System.ComponentModel.DataAnnotations;
using Pmg.Domain;

namespace Pmg.Application;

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
