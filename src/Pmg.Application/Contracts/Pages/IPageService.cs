using Pmg.Domain;

namespace Pmg.Application;

public interface IPageService
{
    Task<PageResult<PageItem>> ListAsync(PageQuery query, CancellationToken ct);
    Task<PageDetail> DetailAsync(string slug, CancellationToken ct);
    Task<PageResult<PageEditorialItem>> DeskAsync(PageActor actor, PageEditorialQuery query, CancellationToken ct);
    Task<PageEditorialDetail> ReadAsync(PageActor actor, Guid id, CancellationToken ct);
    Task<PageEditorialDetail> CreateAsync(PageActor actor, PageInput input, CancellationToken ct);
    Task ChangeAsync(PageActor actor, Guid id, Guid version, PageAction action, CancellationToken ct,
        PageInput? input = null, string? comment = null);
}
