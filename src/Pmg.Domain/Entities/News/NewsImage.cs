namespace Pmg.Domain;

public sealed class NewsImage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string StorageKey { get; init; }
    public required string OwnerId { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public long Bytes { get; init; }
    public DateTime UploadedAt { get; init; } = DateTime.UtcNow;
}
