using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/admin/navigation"), Authorize(Policy = "Administration")]
[ProducesResponseType<ProblemDetails>(400), ProducesResponseType<ProblemDetails>(401)]
[ProducesResponseType<ProblemDetails>(403), ProducesResponseType<ProblemDetails>(409)]
public sealed class NavigationController(INavigationService menus) : ControllerBase
{
    [HttpGet("/api/v1/navigation"), AllowAnonymous]
    public Task<MenuNode[]> Public(CancellationToken ct) => menus.PublicAsync(ct);

    [HttpGet]
    public Task<MenuDraft> Read(CancellationToken ct) => menus.ReadAsync(PageActor.From(User), ct);

    [HttpPut]
    public Task<MenuDraft> Replace(MenuDraft draft, CancellationToken ct) =>
        menus.ChangeAsync(PageActor.From(User), draft.Version, draft.Items, ct);

    [HttpPost("publish")]
    public Task<MenuDraft> Publish(VersionInput input, CancellationToken ct) =>
        menus.ChangeAsync(PageActor.From(User), input.Version, null, ct);
}
