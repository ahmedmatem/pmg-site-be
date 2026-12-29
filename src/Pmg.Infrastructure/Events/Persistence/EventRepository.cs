using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class EventRepository(PmgSiteDbContext db) : IEventRepository
{
    private static EventError Missing() => new(404, "Event resource not found.");
    private IQueryable<SchoolEvent> Public => db.SchoolEvents.AsNoTracking()
        .Where(e => e.PublishedAt != null && e.ArchivedAt == null);

    private IQueryable<SchoolEvent> Visible(EventActor actor) => db.SchoolEvents.AsNoTracking()
        .Where(e => actor.Reviews || e.AuthorId == actor.Id);

    public async Task<EventPage<EventItem>> ListAsync(EventWindow query, CancellationToken ct)
    {
        var rows = Public.Where(query.Overlaps(live: true));
        if (query.Category != null) rows = rows.Where(e => e.Live!.Category.Slug == query.Category);
        var count = await rows.CountAsync(ct);
        var items = await rows.OrderBy(e => e.Live!.Start).ThenBy(e => e.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(e => new EventItem(e.Id, e.Live!.Title, e.Live.Summary, e.Live.Category.Slug,
                e.Live.Location, e.Live.Start, e.Live.End)).ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<EventDetail> DetailAsync(Guid id, CancellationToken ct) =>
        await Public.Where(e => e.Id == id)
            .Select(e => new EventDetail(e.Id, e.Live!.Title, e.Live.Summary, e.Live.Category.Slug,
                e.Live.Location, e.Live.Start, e.Live.End, e.Live.Text))
            .SingleOrDefaultAsync(ct) ?? throw Missing();

    public async Task<EventPage<EventEditorialItem>> DeskAsync(EventActor actor, EventWindow query,
        EventStatus? status, CancellationToken ct)
    {
        var rows = Visible(actor).Where(query.Overlaps(live: false));
        if (status != null) rows = rows.Where(e => e.Status == status);
        if (query.Category != null) rows = rows.Where(e => e.Working.Category.Slug == query.Category);
        var count = await rows.CountAsync(ct);
        var items = await rows.OrderBy(e => e.Working.Start).ThenBy(e => e.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(e => new EventEditorialItem(e.Id, e.Working.Title, e.Status.ToString(), e.Version,
                e.Working.Start, e.Working.End)).ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<EventEditorialDetail> ReadAsync(EventActor actor, Guid id, CancellationToken ct) =>
        await Visible(actor).Where(e => e.Id == id)
            .Select(e => new EventEditorialDetail(e.Id, e.AuthorId, e.EditorId, e.Status.ToString(), e.Version,
                new EventInput(e.Working.Title, e.Working.Summary, e.Working.Text, e.Working.CategoryId,
                    e.Working.Location, Utc(e.Working.Start), Utc(e.Working.End)),
                e.CreatedAt, e.UpdatedAt, e.PublishedAt, e.ArchivedAt,
                db.EventChanges.Where(c => c.EventId == id && c.Action == EventAction.Return)
                    .OrderByDescending(c => c.Id).Select(c => c.Comment).FirstOrDefault()))
            .SingleOrDefaultAsync(ct) ?? throw Missing();

    private static string Utc(DateTime time) =>
        time.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);

    public Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct) =>
        db.EventCategories.AsNoTracking().Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.IsActive)).ToArrayAsync(ct);

    public Task<bool> ActiveAsync(Guid id, CancellationToken ct) =>
        db.EventCategories.AnyAsync(c => c.Id == id && c.IsActive, ct);

    public async Task<EventCategory> CategoryAsync(Guid id, CancellationToken ct) =>
        await db.EventCategories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw Missing();

    public Task SaveCategoryAsync(EventCategory category, bool create, CancellationToken ct)
    {
        if (create) db.EventCategories.Add(category);
        return SaveAsync(ct);
    }

    public async Task<SchoolEvent> FindAsync(Guid id, CancellationToken ct) =>
        await db.SchoolEvents.SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw Missing();

    public Task InsertAsync(SchoolEvent item, CancellationToken ct)
    {
        db.SchoolEvents.Add(item);
        return SaveAsync(ct);
    }

    public Task SaveTransitionAsync(EventChange change, CancellationToken ct)
    {
        db.EventChanges.Add(change);
        return SaveAsync(ct);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new EventError(409, "Reload the event."); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new EventError(409, "Duplicate category.");
        }
    }
}
