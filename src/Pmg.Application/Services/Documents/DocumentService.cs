using Pmg.Domain;

namespace Pmg.Application;

public sealed class DocumentService(IDocumentRepository repository) : IDocumentService
{
    private static DocumentError Conflict() => new(409, "Version or state changed. Reload the resource.");

    public Task<DocumentPage<DocumentItem>> ListAsync(DocumentQuery query, CancellationToken ct) =>
        repository.ListAsync(query.Validate(), ct);

    public Task<DocumentItem> DetailAsync(Guid id, CancellationToken ct) =>
        repository.DetailAsync(id, ct);

    public Task<CategoryDto[]> CategoriesAsync(DocumentActor? actor, CancellationToken ct) =>
        repository.CategoriesAsync(actor?.Admin == true, ct);

    public Task<DocumentPage<DocumentEditorialItem>> DeskAsync(DocumentActor actor, DocumentEditorialQuery query, CancellationToken ct) =>
        repository.DeskAsync(actor, query.Validate(), query.Status == null ? null : Enum.Parse<DocumentStatus>(query.Status), ct);

    public Task<DocumentEditorialDetail> ReadAsync(DocumentActor actor, Guid id, CancellationToken ct) =>
        repository.ReadAsync(actor, id, ct);

    public async Task<CategoryDto> CategoryAsync(DocumentActor actor, Guid? id, CategoryInput input, CancellationToken ct)
    {
        if (!actor.Admin) throw new DocumentError(403, "Administrator access required.");
        var name = DocumentRules.Plain(input.Name);
        DocumentCategory category;
        if (id == null)
        {
            category = new DocumentCategory { Name = name, Slug = NewsRules.Slug(name) };
        }
        else
        {
            category = await repository.CategoryAsync(id.Value, ct);
            category.Name = name;
        }
        category.IsActive = input.IsActive;
        await repository.SaveCategoryAsync(category, id == null, ct);
        return new(category.Id, category.Name, category.Slug, category.IsActive);
    }

    private async Task RequireOwner(DocumentActor actor, DocumentContent content, CancellationToken ct)
    {
        if (!await repository.OwnedAsync(content.UploadedFileId, actor.Id, ct))
            throw new DocumentError(403, "Use your own upload.");
    }

    private async Task ValidateContentAsync(DocumentContent content, CancellationToken ct)
    {
        if (!await repository.ActiveAsync(content.CategoryId, ct))
            throw new DocumentError(400, "Select an active category.");
    }

    public async Task<DocumentEditorialDetail> CreateAsync(DocumentActor actor, DocumentInput input, CancellationToken ct)
    {
        var content = input.Content();
        await ValidateContentAsync(content, ct);
        await RequireOwner(actor, content, ct);
        var item = new SchoolDocument(actor.Id, content);
        await repository.InsertAsync(item, ct);
        return await ReadAsync(actor, item.Id, ct);
    }

    public async Task ChangeAsync(DocumentActor actor, Guid id, Guid version, DocumentAction action,
        CancellationToken ct, DocumentInput? input = null, string? comment = null)
    {
        var item = await repository.FindAsync(id, ct);
        if (!actor.CanChange(item.AuthorId, action))
            throw new DocumentError(403, "Operation not permitted.");
        if (version == Guid.Empty) throw new DocumentError(400, "Version required.");
        if (item.Version != version) throw Conflict();

        var edit = input?.Content();
        if (edit != null && edit.UploadedFileId != item.Working.UploadedFileId)
            await RequireOwner(actor, edit, ct);
        if (action is DocumentAction.Edit or DocumentAction.Submit or DocumentAction.Publish)
            await ValidateContentAsync(edit ?? item.Working, ct);
        try
        {
            var change = item.Apply(action, actor.Id, edit, comment == null ? null : DocumentRules.Plain(comment));
            await repository.SaveTransitionAsync(change, ct);
        }
        catch (InvalidDocumentTransition) { throw Conflict(); }
    }
}
