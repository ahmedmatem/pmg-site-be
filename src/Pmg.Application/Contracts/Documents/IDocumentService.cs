using Pmg.Domain;

namespace Pmg.Application;

public interface IDocumentService
{
    Task<DocumentPage<DocumentItem>> ListAsync(DocumentQuery query, CancellationToken ct);
    Task<DocumentItem> DetailAsync(Guid id, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(DocumentActor? actor, CancellationToken ct);
    Task<CategoryDto> CategoryAsync(DocumentActor actor, Guid? id, CategoryInput input, CancellationToken ct);
    Task<DocumentPage<DocumentEditorialItem>> DeskAsync(DocumentActor actor, DocumentEditorialQuery query, CancellationToken ct);
    Task<DocumentEditorialDetail> ReadAsync(DocumentActor actor, Guid id, CancellationToken ct);
    Task<DocumentEditorialDetail> CreateAsync(DocumentActor actor, DocumentInput input, CancellationToken ct);
    Task ChangeAsync(DocumentActor actor, Guid id, Guid version, DocumentAction action, CancellationToken ct,
        DocumentInput? input = null, string? comment = null);
}
