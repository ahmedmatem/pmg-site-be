namespace Pmg.Domain;

public sealed class EventChange
{
    public long Id { get; init; }
    public Guid EventId { get; init; }
    public required string ActorId { get; init; }
    public EventAction Action { get; init; }
    public DateTime At { get; init; }
    public string? Comment { get; init; }
}
