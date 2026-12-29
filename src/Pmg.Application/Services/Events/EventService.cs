using Pmg.Domain;

namespace Pmg.Application;

public sealed class EventService(IEventRepository repository) : IEventService
{
    private static EventError Conflict() => new(409, "Version or state changed. Reload the resource.");

    public Task<EventPage<EventItem>> ListAsync(EventQuery query, CancellationToken ct) =>
        repository.ListAsync(query.Validate(), ct);

    public Task<EventDetail> DetailAsync(Guid id, CancellationToken ct) =>
        repository.DetailAsync(id, ct);

    public Task<CategoryDto[]> CategoriesAsync(EventActor? actor, CancellationToken ct) =>
        repository.CategoriesAsync(actor?.Admin == true, ct);

    public Task<EventPage<EventEditorialItem>> DeskAsync(EventActor actor, EventEditorialQuery query, CancellationToken ct) =>
        repository.DeskAsync(actor, query.Validate(), query.Status == null ? null : Enum.Parse<EventStatus>(query.Status), ct);

    public Task<EventEditorialDetail> ReadAsync(EventActor actor, Guid id, CancellationToken ct) =>
        repository.ReadAsync(actor, id, ct);

    public async Task<CategoryDto> CategoryAsync(EventActor actor, Guid? id, CategoryInput input, CancellationToken ct)
    {
        if (!actor.Admin) throw new EventError(403, "Administrator access required.");
        var name = EventRules.Plain(input.Name);
        EventCategory category;
        if (id == null)
        {
            category = new EventCategory { Name = name, Slug = NewsRules.Slug(name) };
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

    private async Task ValidateContentAsync(EventContent content, CancellationToken ct)
    {
        if (!await repository.ActiveAsync(content.CategoryId, ct))
            throw new EventError(400, "Select an active category.");
    }

    public async Task<EventEditorialDetail> CreateAsync(EventActor actor, EventInput input, CancellationToken ct)
    {
        var content = input.Content();
        await ValidateContentAsync(content, ct);
        var item = new SchoolEvent(actor.Id, content);
        await repository.InsertAsync(item, ct);
        return await ReadAsync(actor, item.Id, ct);
    }

    public async Task ChangeAsync(EventActor actor, Guid id, Guid version, EventAction action,
        CancellationToken ct, EventInput? input = null, string? comment = null)
    {
        var item = await repository.FindAsync(id, ct);
        if (!actor.CanChange(item.AuthorId, action))
            throw new EventError(403, "Operation not permitted.");
        if (version == Guid.Empty) throw new EventError(400, "Version required.");
        if (item.Version != version) throw Conflict();

        var edit = input?.Content();
        if (action is EventAction.Edit or EventAction.Submit or EventAction.Publish)
            await ValidateContentAsync(edit ?? item.Working, ct);
        try
        {
            var change = item.Apply(action, actor.Id, edit, comment == null ? null : EventRules.Plain(comment));
            await repository.SaveTransitionAsync(change, ct);
        }
        catch (InvalidEventTransition) { throw Conflict(); }
    }
}
