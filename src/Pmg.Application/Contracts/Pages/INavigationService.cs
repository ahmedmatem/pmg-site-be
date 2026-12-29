namespace Pmg.Application;

public interface INavigationService
{
    Task<MenuNode[]> PublicAsync(CancellationToken ct);
    Task<MenuDraft> ReadAsync(PageActor actor, CancellationToken ct);
    Task<MenuDraft> ChangeAsync(PageActor actor, Guid version, MenuItem[]? replacement, CancellationToken ct);
}
