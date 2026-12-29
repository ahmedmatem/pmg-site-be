using System.Security.Claims;
using Pmg.Domain;

namespace Pmg.Application;

public sealed record PageActor(string Id, bool Reviews, bool Admin)
{
    public bool CanChange(string author, PageAction action) =>
        action is PageAction.Publish or PageAction.Return or PageAction.Archive
            ? Reviews : Admin || Id == author;

    public static PageActor From(ClaimsPrincipal user) => new(user.FindFirst(ClaimTypes.NameIdentifier)!.Value,
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Publisher), user.IsInRole(Roles.Admin));
}
