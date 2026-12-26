using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class NewsRepository(PmgSiteDbContext db) : INewsRepository
{
    private static NewsError Missing() => new(404, "News resource not found.");
    private static NewsError Conflict() => new(409, "Version or state changed. Reload the resource.");
    private IQueryable<NewsArticle> Public => db.Articles.AsNoTracking()
        .Where(a => a.PublishedAt != null && a.ArchivedAt == null);

    private static string? Cover(Guid? id) => id == null ? null : $"/api/v1/news/images/{id}";

    public async Task<NewsPage<NewsItem>> ListAsync(NewsQuery query, CancellationToken ct)
    {
        var offset = query.Offset();
        var rows = Public;
        if (query.Category != null) rows = rows.Where(a => a.Live!.Category.Slug == query.Category);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            rows = rows.Where(a => a.Live!.Title.ToLower().Contains(term) || a.Live.Summary.ToLower().Contains(term));
        }
        var total = await rows.CountAsync(ct);
        var items = await rows.OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
            .Skip(offset).Take(query.PageSize)
            .Select(a => new NewsItem(a.Id, a.Slug, a.Live!.Title, a.Live.Summary, a.Live.Category.Slug,
                a.PublishedAt!.Value, Cover(a.Live.CoverId), a.Live.Alt)).ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, total);
    }

    public async Task<NewsDetail> DetailAsync(string slug, CancellationToken ct) =>
        await Public.Where(a => a.Slug == slug)
            .Select(a => new NewsDetail(a.Id, a.Slug, a.Live!.Title, a.Live.Summary, a.Live.Category.Slug,
                a.PublishedAt!.Value, Cover(a.Live.CoverId), a.Live.Alt, a.Live.Text))
            .SingleOrDefaultAsync(ct) ?? throw Missing();

    public Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct) =>
        db.Categories.AsNoTracking().Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.IsActive)).ToArrayAsync(ct);

    private IQueryable<NewsArticle> Visible(NewsActor actor) =>
        db.Articles.AsNoTracking().Where(a => actor.Reviews || a.AuthorId == actor.Id);

    public async Task<NewsPage<EditorialItem>> DeskAsync(NewsActor actor, EditorialQuery query, CancellationToken ct)
    {
        var offset = query.Offset();
        var rows = Visible(actor);
        if (query.Status != null)
        {
            var status = Enum.Parse<NewsStatus>(query.Status);
            rows = rows.Where(a => a.Status == status);
        }
        if (query.Category != null) rows = rows.Where(a => a.Working.Category.Slug == query.Category);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            rows = rows.Where(a => a.Working.Title.ToLower().Contains(term) || a.Working.Summary.ToLower().Contains(term));
        }
        var total = await rows.CountAsync(ct);
        var items = await rows.OrderByDescending(a => a.UpdatedAt).ThenByDescending(a => a.Id)
            .Skip(offset).Take(query.PageSize)
            .Select(a => new EditorialItem(a.Id, a.Slug, a.Working.Title, a.Status.ToString(), a.Version, a.UpdatedAt))
            .ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, total);
    }

    public async Task<EditorialDetail> ReadAsync(NewsActor actor, Guid id, CancellationToken ct) =>
        await Visible(actor).Where(a => a.Id == id)
            .Select(a => new EditorialDetail(a.Id, a.Slug, a.AuthorId, a.EditorId, a.Status.ToString(), a.Version,
                new NewsInput(a.Working.Title, a.Working.Summary, a.Working.Text, a.Working.CategoryId,
                    a.Working.CoverId, a.Working.Alt), a.CreatedAt, a.UpdatedAt, a.PublishedAt, a.ArchivedAt,
                db.NewsEvents.Where(e => e.ArticleId == id && e.Action == NewsAction.Return)
                    .OrderByDescending(e => e.Id).Select(e => e.Comment).FirstOrDefault()))
            .SingleOrDefaultAsync(ct) ?? throw Missing();


    public Task<bool> ActiveAsync(Guid id, CancellationToken ct) =>
        db.Categories.AnyAsync(c => c.Id == id && c.IsActive, ct);

    public Task<bool> OwnsAsync(Guid id, string owner, CancellationToken ct) =>
        db.NewsImages.AnyAsync(i => i.Id == id && i.OwnerId == owner, ct);

    public async Task<NewsCategory> CategoryAsync(Guid id, CancellationToken ct) =>
        await db.Categories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw Missing();

    public async Task<NewsArticle> ArticleAsync(Guid id, CancellationToken ct) =>
        await db.Articles.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw Missing();

    public Task SaveCategoryAsync(NewsCategory category, bool create, CancellationToken ct)
    {
        if (create) db.Categories.Add(category);
        return SaveAsync(ct);
    }

    public Task SaveImageAsync(NewsImage image, CancellationToken ct)
    {
        db.NewsImages.Add(image);
        return SaveAsync(ct);
    }

    public Task SaveTransitionAsync(NewsEvent change, CancellationToken ct)
    {
        db.NewsEvents.Add(change);
        return SaveAsync(ct);
    }

    public async Task<Guid> InsertAsync(string prefix, string author, NewsContent content, CancellationToken ct)
    {
        var family = System.Text.RegularExpressions.Regex.Replace(prefix, "(-[0-9]+)+$", "");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize only competing slug families, including concurrent creates.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({family}, 0))", ct);
        var slug = prefix;
        for (var n = 2; await db.Articles.AnyAsync(a => a.Slug == slug, ct); n++)
            slug = $"{prefix}-{n}";
        var article = new NewsArticle(slug, author, content);
        db.Articles.Add(article);
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return article.Id;
    }

    public async Task<string> VisibleKeyAsync(NewsActor? actor, Guid id, CancellationToken ct)
    {
        var allowed = actor == null
            ? await Public.AnyAsync(a => a.Live!.CoverId == id, ct)
            : await db.NewsImages.AnyAsync(i => i.Id == id && (i.OwnerId == actor.Id ||
                db.Articles.Any(a => a.Working.CoverId == id && (actor.Reviews || a.AuthorId == actor.Id))), ct);
        if (!allowed) throw Missing();
        return await db.NewsImages.Where(i => i.Id == id).Select(i => i.StorageKey).SingleAsync(ct);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw Conflict(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new NewsError(409, "Duplicate news resource.");
        }
    }

}
