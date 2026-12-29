namespace Pmg.Domain;

public sealed class DocumentFile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string OwnerId { get; init; }
    public required string StorageKey { get; init; }
    public required string Name { get; init; }
    public required string ContentType { get; init; }
    public required long Size { get; init; }
    public required string Sha256 { get; init; }
    public DateTime UploadedAt { get; init; } = DateTime.UtcNow;
}
