using Pmg.Domain;

namespace Pmg.Application;

public interface IDocumentRepository
{
    Task<DocumentPage<DocumentItem>> ListAsync(DocumentQuery query, CancellationToken ct);
    Task<DocumentItem> DetailAsync(Guid id, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<DocumentPage<DocumentEditorialItem>> DeskAsync(DocumentActor actor, DocumentQuery query, DocumentStatus? status, CancellationToken ct);
    Task<DocumentEditorialDetail> ReadAsync(DocumentActor actor, Guid id, CancellationToken ct);
    Task<DocumentFile> DownloadAsync(DocumentActor? actor, Guid id, CancellationToken ct);
    Task<bool> OwnedAsync(Guid file, string owner, CancellationToken ct);
    Task<bool> ActiveAsync(Guid id, CancellationToken ct);
    Task<DocumentCategory> CategoryAsync(Guid id, CancellationToken ct);
    Task SaveCategoryAsync(DocumentCategory category, bool create, CancellationToken ct);
    Task InsertAsync(SchoolDocument item, CancellationToken ct);

    // Load and commit the tracked document and audit row in one scope.
    Task<SchoolDocument> FindAsync(Guid id, CancellationToken ct);
    Task SaveTransitionAsync(DocumentChange change, CancellationToken ct);
}
