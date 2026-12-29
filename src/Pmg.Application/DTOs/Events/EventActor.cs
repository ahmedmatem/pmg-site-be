using System.Security.Claims;
using Pmg.Domain;

namespace Pmg.Application;

public sealed record EventActor(string Id, bool Reviews, bool Admin)
{
    public bool CanChange(string author, EventAction action) =>
        action is EventAction.Publish or EventAction.Return or EventAction.Archive
            ? Reviews : Admin || Id == author;

    public static EventActor From(ClaimsPrincipal user) => new(user.FindFirst(ClaimTypes.NameIdentifier)!.Value,
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Publisher), user.IsInRole(Roles.Admin));
}
