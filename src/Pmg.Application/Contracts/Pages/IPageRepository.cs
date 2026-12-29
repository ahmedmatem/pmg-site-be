using Pmg.Domain;

namespace Pmg.Application;

public interface IPageRepository
{
    Task<PageResult<PageItem>> ListAsync(PageQuery query, CancellationToken ct);
    Task<PageDetail> DetailAsync(string slug, CancellationToken ct);
    Task<PageResult<PageEditorialItem>> DeskAsync(PageActor actor, PageEditorialQuery query, CancellationToken ct);
    Task<PageEditorialDetail> ReadAsync(PageActor actor, Guid id, CancellationToken ct);
    Task WriteAsync(Func<Task> operation, CancellationToken ct);
    Task<string> AvailableSlugAsync(string prefix, CancellationToken ct);
    Task<Dictionary<Guid, Guid?>> ParentsAsync(bool live, CancellationToken ct);
    Task<SchoolPage> FindAsync(Guid id, CancellationToken ct);
    void Add(SchoolPage page);
    void Record(PageChange change);
    Task<MenuDraft> MenuAsync(bool live, CancellationToken ct);
    Task<Dictionary<Guid, string>> LinksAsync(Guid[] ids, CancellationToken ct);
    void SaveMenu(MenuDraft draft, bool publish);
}
