using Pmg.Domain;

namespace Pmg.Application;

public interface IEventService
{
    Task<EventPage<EventItem>> ListAsync(EventQuery query, CancellationToken ct);
    Task<EventDetail> DetailAsync(Guid id, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(EventActor? actor, CancellationToken ct);
    Task<CategoryDto> CategoryAsync(EventActor actor, Guid? id, CategoryInput input, CancellationToken ct);
    Task<EventPage<EventEditorialItem>> DeskAsync(EventActor actor, EventEditorialQuery query, CancellationToken ct);
    Task<EventEditorialDetail> ReadAsync(EventActor actor, Guid id, CancellationToken ct);
    Task<EventEditorialDetail> CreateAsync(EventActor actor, EventInput input, CancellationToken ct);
    Task ChangeAsync(EventActor actor, Guid id, Guid version, EventAction action, CancellationToken ct,
        EventInput? input = null, string? comment = null);
}
