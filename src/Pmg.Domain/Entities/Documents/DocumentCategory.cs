namespace Pmg.Domain;

public sealed class DocumentCategory
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Slug { get; init; }
    public bool IsActive { get; set; }
}
