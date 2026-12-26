
namespace Pmg.Application;

public abstract record AccountChange
{
    public sealed record Edit(EditUser Input) : AccountChange;
    public sealed record Assign(string[] Roles) : AccountChange;
    public sealed record Reset(string Password) : AccountChange;

    public void Validate(UserDetails target, string actorId, int activeAdmins)
    {
        if (this is Assign assign)
            Application.Roles.Validate(assign.Roles);
        if (this is Edit { Input: var patch })
        {
            if (patch.DisplayName is null && patch.IsActive is null ||
                patch.DisplayName is not null && string.IsNullOrWhiteSpace(patch.DisplayName))
                throw new AccountError(400, "Provide a name or activity flag.");
            if (patch.IsActive == false && target.Id == actorId)
                throw new AccountError(409, "Self-deactivation is not allowed.");
        }

        var removesAdmin = this is Edit { Input.IsActive: false } ||
            this is Assign replacement && !replacement.Roles.Contains(Application.Roles.Admin);
        if (removesAdmin && target.IsActive && target.Roles.Contains(Application.Roles.Admin) && activeAdmins <= 1)
            throw new AccountError(409, "An active administrator is required.");
    }
}
