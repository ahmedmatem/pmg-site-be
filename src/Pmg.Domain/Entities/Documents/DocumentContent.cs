namespace Pmg.Domain;

public sealed record DocumentContent(string Title, string Summary, Guid CategoryId,
    DateOnly? DocumentDate, Guid UploadedFileId)
{
    public DocumentFile File { get; private set; } = null!;
    public DocumentCategory Category { get; private set; } = null!;
}
