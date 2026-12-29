namespace Pmg.Domain;

public sealed class DocumentChange
{
    public long Id { get; init; }
    public Guid FileId { get; init; }
    public Guid DocumentId { get; init; }
    public required string ActorId { get; init; }
    public DocumentAction Action { get; init; }
    public DateTime At { get; init; }
    public string? Comment { get; init; }
}
