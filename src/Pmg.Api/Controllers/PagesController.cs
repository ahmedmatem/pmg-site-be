using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/pages")]
public sealed class PagesController(IPageService pages) : ControllerBase
{
    [HttpGet, ProducesResponseType<ProblemDetails>(400)]
    public Task<PageResult<PageItem>> List([FromQuery] PageQuery query, CancellationToken ct) =>
        pages.ListAsync(query, ct);

    [HttpGet("{slug}"), ProducesResponseType<ProblemDetails>(404)]
    public Task<PageDetail> Detail(string slug, CancellationToken ct) => pages.DetailAsync(slug, ct);
}
