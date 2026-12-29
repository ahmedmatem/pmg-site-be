namespace Pmg.Application;

public sealed class NavigationService(IPageRepository repository) : INavigationService
{
    private static void RequireAdmin(PageActor actor)
    {
        if (!actor.Admin) throw new PageError(403, "Administrator required.");
    }

    private static Guid[] Targets(MenuItem[] items) =>
        items.Where(i => i.PageId.HasValue).Select(i => i.PageId!.Value).Distinct().ToArray();

    public async Task<MenuNode[]> PublicAsync(CancellationToken ct)
    {
        var items = (await repository.MenuAsync(true, ct)).Items;
        var links = await repository.LinksAsync(Targets(items), ct);
        MenuNode[] Children(Guid? parent) => items
            .Where(i => i.ParentId == parent && (i.PageId == null || links.ContainsKey(i.PageId.Value)))
            .OrderBy(i => i.Order).ThenBy(i => i.Id)
            .Select(i => new MenuNode(i.Label, i.PageId is Guid id ? links[id] : null, Children(i.Id))).ToArray();
        return Children(null);
    }

    public Task<MenuDraft> ReadAsync(PageActor actor, CancellationToken ct)
    {
        RequireAdmin(actor);
        return repository.MenuAsync(false, ct);
    }

    public async Task<MenuDraft> ChangeAsync(PageActor actor, Guid version, MenuItem[]? replacement, CancellationToken ct)
    {
        RequireAdmin(actor);
        if (version == Guid.Empty) throw new PageError(400, "Version required.");
        MenuDraft result = null!;
        await repository.WriteAsync(async () =>
        {
            var current = await repository.MenuAsync(false, ct);
            if (current.Version != version) throw new PageError(409, "Reload the menu.");
            var items = PageRules.Menu(replacement ?? current.Items);
            var ids = Targets(items);
            if ((await repository.LinksAsync(ids, ct)).Count != ids.Length)
                throw new PageError(409, "Menu links require visible pages.");
            result = new(Guid.NewGuid(), items);
            repository.SaveMenu(result, replacement == null);
        }, ct);
        return result;
    }
}
