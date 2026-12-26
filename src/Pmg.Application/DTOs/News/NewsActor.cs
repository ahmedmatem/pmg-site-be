using System.Security.Claims;

namespace Pmg.Application;

public sealed record NewsActor(string Id, bool Reviews, bool Admin)
{
    public static NewsActor From(ClaimsPrincipal user) => new(user.FindFirst(ClaimTypes.NameIdentifier)!.Value,
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Publisher), user.IsInRole(Roles.Admin));
}
