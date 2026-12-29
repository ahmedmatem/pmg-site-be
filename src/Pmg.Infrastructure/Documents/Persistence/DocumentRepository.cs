using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class DocumentRepository(PmgSiteDbContext db) : IDocumentRepository
{
    private static DocumentError Missing() => new(404, "Document resource not found.");
    private IQueryable<SchoolDocument> Public => db.SchoolDocuments.AsNoTracking()
        .Where(e => e.PublishedAt != null && e.ArchivedAt == null);

    private IQueryable<SchoolDocument> Visible(DocumentActor actor) => db.SchoolDocuments.AsNoTracking()
        .Where(e => actor.Reviews || e.AuthorId == actor.Id);

    private static IQueryable<DocumentItem> Metadata(IQueryable<SchoolDocument> rows) =>
        rows.Select(e => new DocumentItem(e.Id, e.Live!.Title, e.Live.Summary, e.Live.Category.Slug,
            e.Live.DocumentDate, e.PublishedAt!.Value, e.Live.File.Name, e.Live.File.ContentType, e.Live.File.Size));

    public async Task<DocumentPage<DocumentItem>> ListAsync(DocumentQuery query, CancellationToken ct)
    {
        var rows = Public;
        if (query.Category != null) rows = rows.Where(e => e.Live!.Category.Slug == query.Category);
        if (query.Search is { } term)
            rows = rows.Where(e => e.Live!.Title.ToLower().Contains(term.ToLower()) ||
                e.Live.Summary.ToLower().Contains(term.ToLower()));
        var count = await rows.CountAsync(ct);
        var items = await Metadata(rows.OrderByDescending(e => e.PublishedAt).ThenBy(e => e.Id)
            .Skip(query.Skip).Take(query.PageSize)).ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<DocumentItem> DetailAsync(Guid id, CancellationToken ct) =>
        await Metadata(Public.Where(e => e.Id == id)).SingleOrDefaultAsync(ct) ?? throw Missing();

    public async Task<DocumentPage<DocumentEditorialItem>> DeskAsync(DocumentActor actor, DocumentQuery query,
        DocumentStatus? status, CancellationToken ct)
    {
        var rows = Visible(actor);
        if (status != null) rows = rows.Where(e => e.Status == status);
        if (query.Category != null) rows = rows.Where(e => e.Working.Category.Slug == query.Category);
        if (query.Search is { } term)
            rows = rows.Where(e => e.Working.Title.ToLower().Contains(term.ToLower()) ||
                e.Working.Summary.ToLower().Contains(term.ToLower()));
        var count = await rows.CountAsync(ct);
        var items = await rows.OrderByDescending(e => e.UpdatedAt).ThenBy(e => e.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(e => new DocumentEditorialItem(e.Id, e.Working.Title, e.Status.ToString(), e.Version))
            .ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<DocumentEditorialDetail> ReadAsync(DocumentActor actor, Guid id, CancellationToken ct) =>
        await Visible(actor).Where(e => e.Id == id)
            .Select(e => new DocumentEditorialDetail(e.Id, e.AuthorId, e.EditorId, e.Status.ToString(), e.Version,
                new DocumentInput(e.Working.Title, e.Working.Summary, e.Working.CategoryId,
                    e.Working.UploadedFileId, e.Working.DocumentDate),
                new UploadedDocument(e.Working.UploadedFileId, e.Working.File.Name, e.Working.File.ContentType, e.Working.File.Size),
                e.CreatedAt, e.UpdatedAt, e.PublishedAt, e.ArchivedAt,
                db.DocumentChanges.Where(c => c.DocumentId == id && c.Action == DocumentAction.Return)
                    .OrderByDescending(c => c.Id).Select(c => c.Comment).FirstOrDefault()))
            .SingleOrDefaultAsync(ct) ?? throw Missing();

    public async Task<DocumentFile> DownloadAsync(DocumentActor? actor, Guid id, CancellationToken ct) =>
        await (actor == null ? Public.Where(d => d.Id == id).Select(d => d.Live!.File)
            : Visible(actor).Where(d => d.Id == id).Select(d => d.Working.File)).SingleOrDefaultAsync(ct)
            ?? throw Missing();

    public Task<bool> OwnedAsync(Guid file, string owner, CancellationToken ct) =>
        db.DocumentFiles.AnyAsync(f => f.Id == file && f.OwnerId == owner, ct);

    public Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct) =>
        db.DocumentCategories.AsNoTracking().Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.IsActive)).ToArrayAsync(ct);

    public Task<bool> ActiveAsync(Guid id, CancellationToken ct) =>
        db.DocumentCategories.AnyAsync(c => c.Id == id && c.IsActive, ct);

    public async Task<DocumentCategory> CategoryAsync(Guid id, CancellationToken ct) =>
        await db.DocumentCategories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw Missing();

    public Task SaveCategoryAsync(DocumentCategory category, bool create, CancellationToken ct)
    {
        if (create) db.DocumentCategories.Add(category);
        return SaveAsync(ct);
    }

    public async Task<SchoolDocument> FindAsync(Guid id, CancellationToken ct) =>
        await db.SchoolDocuments.SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw Missing();

    public Task InsertAsync(SchoolDocument item, CancellationToken ct)
    {
        db.SchoolDocuments.Add(item);
        db.DocumentChanges.Add(new DocumentChange { DocumentId = item.Id, FileId = item.Working.UploadedFileId,
            ActorId = item.AuthorId, At = item.CreatedAt, Action = DocumentAction.Create });
        return SaveAsync(ct);
    }

    public Task SaveTransitionAsync(DocumentChange change, CancellationToken ct)
    {
        db.DocumentChanges.Add(change);
        return SaveAsync(ct);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(71642002)", ct);
        var change = db.DocumentChanges.Local.SingleOrDefault();
        if (change?.Action is DocumentAction.Create or DocumentAction.Edit or DocumentAction.Submit or DocumentAction.Publish)
        {
            var category = db.SchoolDocuments.Local.Single().Working.CategoryId;
            if (!await ActiveAsync(category, ct)) throw new DocumentError(400, "Select an active category.");
        }
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new DocumentError(409, "Reload the document."); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new DocumentError(409, "Duplicate category.");
        }
    }
}
