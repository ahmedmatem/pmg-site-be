namespace Pmg.Domain;

public sealed record EventContent(string Title, string Summary, string Text, Guid CategoryId,
    string Location, DateTime Start, DateTime End)
{
    public EventCategory Category { get; private set; } = null!;
}
