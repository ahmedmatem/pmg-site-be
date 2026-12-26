using Pmg.Domain;

namespace Pmg.Application;

public interface INewsService
{
    Task<NewsPage<NewsItem>> ListAsync(NewsQuery query, CancellationToken ct);
    Task<NewsDetail> DetailAsync(string slug, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(NewsActor? actor, CancellationToken ct);
    Task<CategoryDto> CategoryAsync(NewsActor actor, Guid? id, CategoryInput input, CancellationToken ct);
    Task<NewsPage<EditorialItem>> DeskAsync(NewsActor actor, EditorialQuery query, CancellationToken ct);
    Task<EditorialDetail> ReadAsync(NewsActor actor, Guid id, CancellationToken ct);
    Task<EditorialDetail> CreateAsync(NewsActor actor, NewsInput input, CancellationToken ct);
    Task ChangeAsync(NewsActor actor, Guid id, Guid version, NewsAction action, CancellationToken ct,
        NewsInput? input = null, string? comment = null);
    Task<ImageInfo> UploadAsync(NewsActor actor, Stream stream, CancellationToken ct);
    Task<Stream> OpenAsync(NewsActor? actor, Guid id, CancellationToken ct);
}
