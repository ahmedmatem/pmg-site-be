using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/admin/events"), Authorize(Policy = "NewsDesk")]
[ProducesResponseType<ProblemDetails>(400), ProducesResponseType<ProblemDetails>(401)]
[ProducesResponseType<ProblemDetails>(403), ProducesResponseType<ProblemDetails>(404)]
[ProducesResponseType<ProblemDetails>(409)]
public sealed class EventEditorialController(IEventService events) : ControllerBase
{
    private EventActor Actor => EventActor.From(User);

    [HttpGet]
    public Task<EventPage<EventEditorialItem>> List([FromQuery] EventEditorialQuery query, CancellationToken ct) =>
        events.DeskAsync(Actor, query, ct);

    [HttpGet("{id:guid}")]
    public Task<EventEditorialDetail> Read(Guid id, CancellationToken ct) => events.ReadAsync(Actor, id, ct);

    [HttpPost, ProducesResponseType<EventEditorialDetail>(201)]
    public async Task<IActionResult> Create(EventInput input, CancellationToken ct)
    {
        var item = await events.CreateAsync(Actor, input, ct);
        return CreatedAtAction(nameof(Read), new { item.Id }, item);
    }

    [HttpPut("{id:guid}"), ProducesResponseType(204)]
    public Task<IActionResult> Edit(Guid id, EditEvent input, CancellationToken ct) =>
        Change(id, input.Version, EventAction.Edit, ct, input.Content);

    [HttpPost("{id:guid}/submit"), ProducesResponseType(204)]
    public Task<IActionResult> Submit(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, EventAction.Submit, ct);

    [HttpPost("{id:guid}/draft"), ProducesResponseType(204)]
    public Task<IActionResult> Draft(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, EventAction.Draft, ct);

    [HttpPost("{id:guid}/return"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Return(Guid id, ReturnEvent input, CancellationToken ct) =>
        Change(id, input.Version, EventAction.Return, ct, comment: input.Comment);

    [HttpPost("{id:guid}/publish"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Publish(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, EventAction.Publish, ct);

    [HttpPost("{id:guid}/archive"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Archive(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, EventAction.Archive, ct);

    private async Task<IActionResult> Change(Guid id, Guid version, EventAction action, CancellationToken ct,
        EventInput? content = null, string? comment = null)
    {
        await events.ChangeAsync(Actor, id, version, action, ct, content, comment);
        return NoContent();
    }

    [HttpGet("categories"), Authorize(Policy = "Administration")]
    public Task<CategoryDto[]> Categories(CancellationToken ct) => events.CategoriesAsync(Actor, ct);

    [HttpPost("categories"), Authorize(Policy = "Administration"), ProducesResponseType<CategoryDto>(201)]
    public async Task<IActionResult> CreateCategory(CategoryInput input, CancellationToken ct) =>
        StatusCode(201, await events.CategoryAsync(Actor, null, input, ct));

    [HttpPut("categories/{id:guid}"), Authorize(Policy = "Administration")]
    public Task<CategoryDto> UpdateCategory(Guid id, CategoryInput input, CancellationToken ct) =>
        events.CategoryAsync(Actor, id, input, ct);

}
