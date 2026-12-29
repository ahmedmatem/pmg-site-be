using Pmg.Domain;

namespace Pmg.Application;

public sealed class PageService(IPageRepository repository) : IPageService
{
    public Task<PageResult<PageItem>> ListAsync(PageQuery query, CancellationToken ct) =>
        repository.ListAsync(query, ct);

    public Task<PageDetail> DetailAsync(string slug, CancellationToken ct) => repository.DetailAsync(slug, ct);

    public Task<PageResult<PageEditorialItem>> DeskAsync(PageActor actor, PageEditorialQuery query, CancellationToken ct) =>
        repository.DeskAsync(actor, query, ct);

    public Task<PageEditorialDetail> ReadAsync(PageActor actor, Guid id, CancellationToken ct) =>
        repository.ReadAsync(actor, id, ct);

    private async Task CheckParent(Guid id, Guid? parent, bool live, CancellationToken ct)
    {
        if (parent == null) return;
        var graph = await repository.ParentsAsync(live, ct);
        if (!PageHierarchy.Allows(id, parent, graph))
            throw new PageError(409, "Unavailable parent or cyclic page hierarchy.");
    }

    public async Task<PageEditorialDetail> CreateAsync(PageActor actor, PageInput input, CancellationToken ct)
    {
        var content = PageRules.Content(input);
        Guid id = default;
        await repository.WriteAsync(async () =>
        {
            var slug = await repository.AvailableSlugAsync(NewsRules.Slug(content.Title), ct);
            var page = new SchoolPage(slug, actor.Id, content);
            id = page.Id;
            await CheckParent(id, content.ParentId, false, ct);
            repository.Add(page);
            repository.Record(new PageChange { PageId = id, ActorId = actor.Id, Action = PageAction.Create, At = page.CreatedAt });
        }, ct);
        return await ReadAsync(actor, id, ct);
    }

    public Task ChangeAsync(PageActor actor, Guid id, Guid version, PageAction action, CancellationToken ct,
        PageInput? input = null, string? comment = null) =>
        repository.WriteAsync(async () =>
        {
            var page = await repository.FindAsync(id, ct);
            if (!actor.CanChange(page.AuthorId, action)) throw new PageError(403, "Operation not permitted.");
            if (version == Guid.Empty) throw new PageError(400, "Version required.");
            if (version != page.Version) throw new PageError(409, "Reload the page.");
            var edit = input == null ? null : PageRules.Content(input);
            if (edit != null) await CheckParent(id, edit.ParentId, false, ct);
            if (action == PageAction.Publish) await CheckParent(id, page.Working.ParentId, true, ct);
            try
            {
                repository.Record(page.Apply(action, actor.Id, edit, comment == null ? null : PageRules.Plain(comment, 1000)));
            }
            catch (InvalidPageTransition) { throw new PageError(409, "Invalid page transition."); }
        }, ct);
}
