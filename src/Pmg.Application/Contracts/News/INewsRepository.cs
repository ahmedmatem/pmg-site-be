using Pmg.Domain;

namespace Pmg.Application;

public interface INewsRepository
{
    Task<NewsPage<NewsItem>> ListAsync(NewsQuery query, CancellationToken ct);
    Task<NewsDetail> DetailAsync(string slug, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<NewsPage<EditorialItem>> DeskAsync(NewsActor actor, EditorialQuery query, CancellationToken ct);
    Task<EditorialDetail> ReadAsync(NewsActor actor, Guid id, CancellationToken ct);
    Task<bool> ActiveAsync(Guid id, CancellationToken ct);
    Task<bool> OwnsAsync(Guid id, string owner, CancellationToken ct);
    Task<NewsCategory> CategoryAsync(Guid id, CancellationToken ct);
    Task SaveCategoryAsync(NewsCategory category, bool create, CancellationToken ct);
    Task SaveImageAsync(NewsImage image, CancellationToken ct);
    Task<string> VisibleKeyAsync(NewsActor? actor, Guid id, CancellationToken ct);

    // Allocate a unique slug and insert in one locked transaction.
    Task<Guid> InsertAsync(string prefix, string author, NewsContent content, CancellationToken ct);

    // Load for editing in this scope. Commit tracked article and event together with a version check.
    Task<NewsArticle> ArticleAsync(Guid id, CancellationToken ct);
    Task SaveTransitionAsync(NewsEvent change, CancellationToken ct);
}
