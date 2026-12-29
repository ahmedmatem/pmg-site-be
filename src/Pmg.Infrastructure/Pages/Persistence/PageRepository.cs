using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class PageRepository(PmgSiteDbContext db) : IPageRepository
{
    private static PageError Missing() => new(404, "Page not found.");

    // Start at published roots. A disconnected branch cannot enter the public set.
    private IQueryable<SchoolPage> Visible()
    {
        var ids = db.Database.SqlQueryRaw<Guid>("""
            WITH RECURSIVE tree AS (
                SELECT "Id" FROM "SchoolPages"
                WHERE "Live_ParentId" IS NULL AND "PublishedAt" IS NOT NULL AND "ArchivedAt" IS NULL
                UNION ALL
                SELECT p."Id" FROM "SchoolPages" p JOIN tree t ON p."Live_ParentId" = t."Id"
                WHERE p."PublishedAt" IS NOT NULL AND p."ArchivedAt" IS NULL
            )
            SELECT "Id" AS "Value" FROM tree
            """);
        return db.SchoolPages.AsNoTracking().Where(p => ids.Contains(p.Id));
    }

    public async Task<PageResult<PageItem>> ListAsync(PageQuery query, CancellationToken ct)
    {
        var skip = query.Offset();
        var rows = Visible();
        if (query.Parent != null) rows = rows.Where(p => p.Live!.ParentId == query.Parent);
        var count = await rows.CountAsync(ct);
        var items = await rows.OrderBy(p => p.Live!.Order).ThenBy(p => p.Id).Skip(skip).Take(query.PageSize)
            .Select(p => new PageItem(p.Id, p.Slug, p.Live!.Title, p.Live.Summary, p.Live.ParentId, p.Live.Order))
            .ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<PageDetail> DetailAsync(string slug, CancellationToken ct) =>
        await Visible().Where(p => p.Slug == slug)
            .Select(p => new PageDetail(p.Id, p.Slug, p.Live!.Title, p.Live.Summary, p.Live.Text,
                p.Live.SeoTitle, p.Live.SeoDescription, p.Live.ParentId,
                db.SchoolPages.Where(a => a.Id == p.Live.ParentId).Select(a => a.Slug).FirstOrDefault(), p.Live.Order))
            .SingleOrDefaultAsync(ct) ?? throw Missing();

    private IQueryable<SchoolPage> Desk(PageActor actor) =>
        db.SchoolPages.AsNoTracking().Where(p => actor.Reviews || p.AuthorId == actor.Id);

    public async Task<PageResult<PageEditorialItem>> DeskAsync(PageActor actor, PageEditorialQuery query, CancellationToken ct)
    {
        var skip = query.Offset();
        var rows = Desk(actor);
        if (query.Parent != null) rows = rows.Where(p => p.Working.ParentId == query.Parent);
        if (query.Status != null)
        {
            var status = Enum.Parse<PageStatus>(query.Status);
            rows = rows.Where(p => p.Status == status);
        }
        var count = await rows.CountAsync(ct);
        var items = await rows.OrderBy(p => p.Working.Order).ThenBy(p => p.Id).Skip(skip).Take(query.PageSize)
            .Select(p => new PageEditorialItem(p.Id, p.Slug, p.Working.Title, p.Status.ToString(), p.Version))
            .ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<PageEditorialDetail> ReadAsync(PageActor actor, Guid id, CancellationToken ct) =>
        await Desk(actor).Where(p => p.Id == id)
            .Select(p => new PageEditorialDetail(p.Id, p.Slug, p.AuthorId, p.EditorId, p.Status.ToString(), p.Version,
                new PageInput(p.Working.Title, p.Working.Summary, p.Working.Text, p.Working.SeoTitle,
                    p.Working.SeoDescription, p.Working.ParentId, p.Working.Order),
                p.CreatedAt, p.UpdatedAt, p.PublishedAt, p.ArchivedAt,
                db.PageChanges.Where(c => c.PageId == id && c.Action == PageAction.Return)
                    .OrderByDescending(c => c.Id).Select(c => c.Comment).FirstOrDefault()))
            .SingleOrDefaultAsync(ct) ?? throw Missing();

    public async Task WriteAsync(Func<Task> operation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Same lock as administration. READ COMMITTED refreshes the graph after waiting.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(71642002)", ct);
        await operation();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new PageError(409, "Reload before saving."); }
        await tx.CommitAsync(ct);
    }

    public async Task<string> AvailableSlugAsync(string prefix, CancellationToken ct)
    {
        var slug = prefix;
        for (var n = 2; await db.SchoolPages.AnyAsync(p => p.Slug == slug, ct); n++)
            slug = $"{prefix}-{n}";
        return slug;
    }

    public Task<Dictionary<Guid, Guid?>> ParentsAsync(bool live, CancellationToken ct) =>
        live ? Visible().Select(p => new { p.Id, p.Live!.ParentId }).ToDictionaryAsync(p => p.Id, p => p.ParentId, ct)
            : db.SchoolPages.Where(p => p.ArchivedAt == null).Select(p => new { p.Id, p.Working.ParentId })
                .ToDictionaryAsync(p => p.Id, p => p.ParentId, ct);

    public async Task<SchoolPage> FindAsync(Guid id, CancellationToken ct) =>
        await db.SchoolPages.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw Missing();

    public void Add(SchoolPage page) => db.SchoolPages.Add(page);
    public void Record(PageChange change) => db.PageChanges.Add(change);

    public Task<Dictionary<Guid, string>> LinksAsync(Guid[] ids, CancellationToken ct) =>
        Visible().Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Slug })
            .ToDictionaryAsync(p => p.Id, p => p.Slug, ct);

    public async Task<MenuDraft> MenuAsync(bool live, CancellationToken ct)
    {
        var menu = await db.Menus.SingleAsync(ct);
        return new(menu.Version, JsonSerializer.Deserialize<MenuItem[]>(live ? menu.Live : menu.Working)!);
    }

    public void SaveMenu(MenuDraft draft, bool publish)
    {
        var menu = db.Menus.Local.Single();
        menu.Version = draft.Version;
        if (publish) menu.Live = menu.Working;
        else menu.Working = JsonSerializer.Serialize(draft.Items);
    }
}
