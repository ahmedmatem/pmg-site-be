namespace Pmg.Domain;

public sealed class NewsEvent
{
    public long Id { get; init; }
    public Guid ArticleId { get; init; }
    public required string ActorId { get; init; }
    public NewsAction Action { get; init; }
    public DateTime At { get; init; }
    public string? Comment { get; init; }
}
