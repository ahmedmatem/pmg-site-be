using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/admin/pages"), Authorize(Policy = "NewsDesk")]
[ProducesResponseType<ProblemDetails>(400), ProducesResponseType<ProblemDetails>(401)]
[ProducesResponseType<ProblemDetails>(403), ProducesResponseType<ProblemDetails>(404)]
[ProducesResponseType<ProblemDetails>(409)]
public sealed class PageEditorialController(IPageService pages) : ControllerBase
{
    private PageActor Actor => PageActor.From(User);

    [HttpGet]
    public Task<PageResult<PageEditorialItem>> List([FromQuery] PageEditorialQuery query, CancellationToken ct) =>
        pages.DeskAsync(Actor, query, ct);

    [HttpGet("{id:guid}")]
    public Task<PageEditorialDetail> Read(Guid id, CancellationToken ct) => pages.ReadAsync(Actor, id, ct);

    [HttpPost, ProducesResponseType<PageEditorialDetail>(201)]
    public async Task<IActionResult> Create(PageInput input, CancellationToken ct)
    {
        var item = await pages.CreateAsync(Actor, input, ct);
        return CreatedAtAction(nameof(Read), new { item.Id }, item);
    }

    [HttpPut("{id:guid}"), ProducesResponseType(204)]
    public Task<IActionResult> Edit(Guid id, EditPage input, CancellationToken ct) =>
        Change(id, input.Version, PageAction.Edit, ct, input.Content);

    [HttpPost("{id:guid}/submit"), ProducesResponseType(204)]
    public Task<IActionResult> Submit(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, PageAction.Submit, ct);

    [HttpPost("{id:guid}/draft"), ProducesResponseType(204)]
    public Task<IActionResult> Draft(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, PageAction.Draft, ct);

    [HttpPost("{id:guid}/return"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Return(Guid id, ReturnPage input, CancellationToken ct) =>
        Change(id, input.Version, PageAction.Return, ct, comment: input.Comment);

    [HttpPost("{id:guid}/publish"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Publish(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, PageAction.Publish, ct);

    [HttpPost("{id:guid}/archive"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Archive(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, PageAction.Archive, ct);

    private async Task<IActionResult> Change(Guid id, Guid version, PageAction action, CancellationToken ct,
        PageInput? content = null, string? comment = null)
    {
        await pages.ChangeAsync(Actor, id, version, action, ct, content, comment);
        return NoContent();
    }
}
