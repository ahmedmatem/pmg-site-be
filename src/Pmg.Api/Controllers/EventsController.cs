using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/events")]
[ProducesResponseType<ProblemDetails>(400)]
public sealed class EventsController(IEventService events) : ControllerBase
{
    [HttpGet]
    public Task<EventPage<EventItem>> List([FromQuery] EventQuery query, CancellationToken ct) =>
        events.ListAsync(query, ct);

    [HttpGet("{id:guid}"), ProducesResponseType<ProblemDetails>(404)]
    public Task<EventDetail> Detail(Guid id, CancellationToken ct) => events.DetailAsync(id, ct);

    [HttpGet("categories")]
    public Task<CategoryDto[]> Categories(CancellationToken ct) => events.CategoriesAsync(null, ct);

}
