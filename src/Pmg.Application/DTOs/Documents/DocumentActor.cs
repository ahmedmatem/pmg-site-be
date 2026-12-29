using System.Security.Claims;
using Pmg.Domain;

namespace Pmg.Application;

public sealed record DocumentActor(string Id, bool Reviews, bool Admin)
{
    public bool CanChange(string author, DocumentAction action) =>
        action is DocumentAction.Publish or DocumentAction.Return or DocumentAction.Archive
            ? Reviews : Admin || Id == author;

    public static DocumentActor From(ClaimsPrincipal user) => new(user.FindFirst(ClaimTypes.NameIdentifier)!.Value,
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Publisher), user.IsInRole(Roles.Admin));
}
