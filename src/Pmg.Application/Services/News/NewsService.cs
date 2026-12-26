using Pmg.Domain;

namespace Pmg.Application;

public sealed class NewsService(INewsRepository repository, INewsImages images) : INewsService
{
    private static NewsError Conflict() => new(409, "Version or state changed. Reload the resource.");

    public Task<NewsPage<NewsItem>> ListAsync(NewsQuery query, CancellationToken ct) =>
        repository.ListAsync(query, ct);

    public Task<NewsDetail> DetailAsync(string slug, CancellationToken ct) =>
        repository.DetailAsync(slug, ct);

    public Task<CategoryDto[]> CategoriesAsync(NewsActor? actor, CancellationToken ct) =>
        repository.CategoriesAsync(actor?.Admin == true, ct);

    public Task<NewsPage<EditorialItem>> DeskAsync(NewsActor actor, EditorialQuery query, CancellationToken ct) =>
        repository.DeskAsync(actor, query, ct);

    public Task<EditorialDetail> ReadAsync(NewsActor actor, Guid id, CancellationToken ct) =>
        repository.ReadAsync(actor, id, ct);

    public async Task<CategoryDto> CategoryAsync(NewsActor actor, Guid? id, CategoryInput input, CancellationToken ct)
    {
        if (!actor.Admin) throw new NewsError(403, "Administrator access required.");
        var name = NewsRules.Plain(input.Name);
        NewsCategory category;
        if (id == null)
        {
            category = new NewsCategory { Name = name, Slug = NewsRules.Slug(name) };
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

    private async Task ValidateContentAsync(NewsActor actor, NewsContent content, Guid? previous, CancellationToken ct)
    {
        if (!await repository.ActiveAsync(content.CategoryId, ct))
            throw new NewsError(400, "Select an active category.");
        if (content.CoverId is Guid cover && cover != previous &&
            !await repository.OwnsAsync(cover, actor.Id, ct))
            throw new NewsError(403, "Use your own uploaded cover.");
    }

    public async Task<EditorialDetail> CreateAsync(NewsActor actor, NewsInput input, CancellationToken ct)
    {
        var content = input.Content();
        await ValidateContentAsync(actor, content, null, ct);
        var prefix = NewsRules.Slug(content.Title);
        var id = await repository.InsertAsync(prefix, actor.Id, content, ct);
        return await ReadAsync(actor, id, ct);
    }

    public async Task ChangeAsync(NewsActor actor, Guid id, Guid version, NewsAction action,
        CancellationToken ct, NewsInput? input = null, string? comment = null)
    {
        var article = await repository.ArticleAsync(id, ct);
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
            var change = article.Apply(action, actor.Id, edit, comment == null ? null : NewsRules.Plain(comment));
            await repository.SaveTransitionAsync(change, ct);
        }
        catch (InvalidNewsTransition) { throw Conflict(); }
    }

    public async Task<ImageInfo> UploadAsync(NewsActor actor, Stream stream, CancellationToken ct)
    {
        var image = await images.SaveAsync(stream, ct);
        try
        {
            await repository.SaveImageAsync(new NewsImage { Id = image.Id, StorageKey = INewsImages.Key(image.Id), OwnerId = actor.Id, Width = image.Width,
                Height = image.Height, Bytes = image.Bytes }, ct);
            return image;
        }
        catch
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await images.RemoveAsync(image.Id, timeout.Token); }
            catch (Exception e) when (e is NewsError or OperationCanceledException)
            {
                Console.Error.WriteLine($"Cover cleanup failed for {image.Id}.");
            }
            throw;
        }
    }

    public async Task<Stream> OpenAsync(NewsActor? actor, Guid id, CancellationToken ct)
    {
        var key = await repository.VisibleKeyAsync(actor, id, ct);
        return await images.OpenAsync(key, ct);
    }
}
