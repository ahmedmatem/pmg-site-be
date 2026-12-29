namespace Pmg.Domain;

public sealed class PageChange
{
    public long Id { get; init; }
    public Guid PageId { get; init; }
    public required string ActorId { get; init; }
    public PageAction Action { get; init; }
    public DateTime At { get; init; }
    public string? Comment { get; init; }
}
