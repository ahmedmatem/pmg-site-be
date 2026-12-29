using Pmg.Domain;

namespace Pmg.Application;

public interface IEventRepository
{
    Task<EventPage<EventItem>> ListAsync(EventWindow query, CancellationToken ct);
    Task<EventDetail> DetailAsync(Guid id, CancellationToken ct);
    Task<CategoryDto[]> CategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<EventPage<EventEditorialItem>> DeskAsync(EventActor actor, EventWindow query, EventStatus? status, CancellationToken ct);
    Task<EventEditorialDetail> ReadAsync(EventActor actor, Guid id, CancellationToken ct);
    Task<bool> ActiveAsync(Guid id, CancellationToken ct);
    Task<EventCategory> CategoryAsync(Guid id, CancellationToken ct);
    Task SaveCategoryAsync(EventCategory category, bool create, CancellationToken ct);
    Task InsertAsync(SchoolEvent item, CancellationToken ct);

    // Load and commit the tracked event and audit row in one scope.
    Task<SchoolEvent> FindAsync(Guid id, CancellationToken ct);
    Task SaveTransitionAsync(EventChange change, CancellationToken ct);
}
