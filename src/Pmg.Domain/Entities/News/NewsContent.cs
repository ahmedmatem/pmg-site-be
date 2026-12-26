namespace Pmg.Domain;

public sealed record NewsContent(string Title, string Summary, string Text, Guid CategoryId,
    Guid? CoverId, string? Alt)
{
    public NewsCategory Category { get; private set; } = null!;
}
