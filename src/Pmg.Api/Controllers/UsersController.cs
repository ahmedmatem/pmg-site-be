using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/admin/users"), Authorize(Policy = "Administration")]
public sealed class UsersController(IAccounts accounts) : ControllerBase
{
    [HttpGet]
    public Task<UserPage> List(CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) =>
        accounts.ListAsync(search, page, pageSize, ct);

    [HttpGet("{id}")]
    public Task<UserDetails> Get(string id) => accounts.GetAsync(id);

    [HttpPost]
    public async Task<ActionResult<UserDetails>> Create(CreateUser input, CancellationToken ct)
    {
        var user = await accounts.CreateAsync(User, input, ct);
        return CreatedAtAction(nameof(Get), new { user.Id }, user);
    }

    [HttpPatch("{id}")]
    public Task<IActionResult> Edit(string id, EditUser input, CancellationToken ct) =>
        Change(id, new AccountChange.Edit(input), ct);

    [HttpPut("{id}/roles")]
    public Task<IActionResult> Roles(string id, ReplaceRoles input, CancellationToken ct) =>
        Change(id, new AccountChange.Assign(input.Roles), ct);

    [HttpPost("{id}/password")]
    public Task<IActionResult> Reset(string id, NewPassword input, CancellationToken ct) =>
        Change(id, new AccountChange.Reset(input.Password), ct);

    private async Task<IActionResult> Change(string id, AccountChange change, CancellationToken ct)
    {
        await accounts.ChangeAsync(User, id, change, ct);
        return NoContent();
    }
}
