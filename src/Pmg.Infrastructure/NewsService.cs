using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class NewsService(PmgSiteDbContext db, INewsImages images) : INewsService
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

    public async Task<CategoryDto> CategoryAsync(Guid? id, CategoryInput input, CancellationToken ct)
    {
        var name = NewsRules.Plain(input.Name);
        NewsCategory category;
        if (id == null)
        {
            category = new NewsCategory { Name = name, Slug = NewsRules.Slug(name) };
            db.Categories.Add(category);
        }
        else
        {
            category = await db.Categories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw Missing();
            category.Name = name;
        }
        category.IsActive = input.IsActive;
        await SaveAsync(ct);
        return new(category.Id, category.Name, category.Slug, category.IsActive);
    }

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

    private async Task ValidateContentAsync(NewsActor actor, NewsContent content, Guid? previous, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == content.CategoryId && c.IsActive, ct))
            throw new NewsError(400, "Select an active category.");
        if (content.CoverId is Guid cover && cover != previous &&
            !await db.NewsImages.AnyAsync(i => i.Id == cover && i.OwnerId == actor.Id, ct))
            throw new NewsError(403, "Use your own uploaded cover.");
    }

    public async Task<EditorialDetail> CreateAsync(NewsActor actor, NewsInput input, CancellationToken ct)
    {
        var content = input.Content();
        await ValidateContentAsync(actor, content, null, ct);
        var prefix = NewsRules.Slug(content.Title);
        var family = System.Text.RegularExpressions.Regex.Replace(prefix, "(-[0-9]+)+$", "");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize only competing slug families, including concurrent creates.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({family}, 0))", ct);
        var slug = prefix;
        for (var n = 2; await db.Articles.AnyAsync(a => a.Slug == slug, ct); n++)
            slug = $"{prefix}-{n}";
        var article = new NewsArticle(slug, actor.Id, content);
        db.Articles.Add(article);
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return await ReadAsync(actor, article.Id, ct);
    }

    public async Task ChangeAsync(NewsActor actor, Guid id, Guid version, NewsAction action,
        CancellationToken ct, NewsInput? input = null, string? comment = null)
    {
        var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw Missing();
        var review = action is NewsAction.Publish or NewsAction.Return or NewsAction.Archive;
        if (review ? !actor.Reviews : !actor.Admin && actor.Id != article.AuthorId)
            throw new NewsError(403, "Operation not permitted.");
        if (version == Guid.Empty) throw new NewsError(400, "Version required.");
        if (article.Version != version) throw Conflict();

        var edit = input?.Content();
        if (action is NewsAction.Edit or NewsAction.Submit or NewsAction.Publish)
            await ValidateContentAsync(actor, edit ?? article.Working, article.Working.CoverId, ct);
        try
        {
            db.NewsEvents.Add(article.Apply(action, actor.Id, edit, comment == null ? null : NewsRules.Plain(comment)));
        }
        catch (InvalidNewsTransition) { throw Conflict(); }
        await SaveAsync(ct);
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

    public async Task<ImageInfo> UploadAsync(NewsActor actor, Stream stream, CancellationToken ct)
    {
        var image = await images.SaveAsync(stream, ct);
        try
        {
            db.NewsImages.Add(new NewsImage { Id = image.Id, OwnerId = actor.Id, Width = image.Width,
                Height = image.Height, Bytes = image.Bytes });
            await SaveAsync(ct);
            return image;
        }
        catch
        {
            images.Remove(image.Id);
            throw;
        }
    }

    public async Task<Stream> OpenAsync(NewsActor? actor, Guid id, CancellationToken ct)
    {
        var allowed = actor == null
            ? await Public.AnyAsync(a => a.Live!.CoverId == id, ct)
            : await db.NewsImages.AnyAsync(i => i.Id == id && (i.OwnerId == actor.Id ||
                db.Articles.Any(a => a.Working.CoverId == id && (actor.Reviews || a.AuthorId == actor.Id))), ct);
        return allowed ? images.Open(id) : throw Missing();
    }
}
