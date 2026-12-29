namespace Pmg.Domain;

public sealed class SchoolDocument
{
    private SchoolDocument() { }

    public SchoolDocument(string author, DocumentContent content)
    {
        AuthorId = EditorId = author;
        Working = content;
        CreatedAt = UpdatedAt = DateTime.UtcNow;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string AuthorId { get; private set; } = null!;
    public string EditorId { get; private set; } = null!;
    public DocumentContent Working { get; private set; } = null!;
    public DocumentContent? Live { get; private set; }
    public DocumentStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public DateTime? ArchivedAt { get; private set; }
    public Guid Version { get; private set; } = Guid.NewGuid();

    public DocumentChange Apply(DocumentAction action, string actor, DocumentContent? edit = null, string? comment = null)
    {
        var now = DateTime.UtcNow;
        switch (Status, action)
        {
            case (DocumentStatus.Draft, DocumentAction.Edit) when edit != null:
                Working = edit;
                EditorId = actor;
                break;
            case (DocumentStatus.Draft, DocumentAction.Submit):
                Status = DocumentStatus.PendingReview;
                break;
            case (DocumentStatus.PendingReview, DocumentAction.Return) when !string.IsNullOrWhiteSpace(comment):
                Status = DocumentStatus.Draft;
                break;
            case (DocumentStatus.PendingReview, DocumentAction.Publish):
                Live = Working with { };
                PublishedAt = now;
                Status = DocumentStatus.Published;
                break;
            case (DocumentStatus.Published, DocumentAction.Draft):
                Status = DocumentStatus.Draft;
                break;
            case (_, DocumentAction.Archive) when Live != null && ArchivedAt == null:
                ArchivedAt = now;
                Status = DocumentStatus.Archived;
                break;
            default:
                throw new InvalidDocumentTransition();
        }

        UpdatedAt = now;
        Version = Guid.NewGuid();
        return new DocumentChange { DocumentId = Id, FileId = Working.UploadedFileId, ActorId = actor, Action = action, At = now, Comment = comment };
    }
}
