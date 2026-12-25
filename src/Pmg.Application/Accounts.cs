using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Pmg.Application;

public static class Roles
{
    public const string Admin = "Admin", Publisher = "Publisher", Editor = "Editor";

    public static void Validate(string[] roles)
    {
        if (roles.Length is < 1 or > 3 || roles.Distinct().Count() != roles.Length ||
            roles.Any(role => role is not (Admin or Publisher or Editor)))
            throw new AccountError(400, "Specify distinct supported roles.");
    }
}

public sealed class AccountError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed record Login([Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(256)] string Password);
public sealed record CreateUser([Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(120)] string DisplayName, [Required, MaxLength(256)] string Password,
    [Required] string[] Roles);
public sealed record EditUser([MaxLength(120)] string? DisplayName, bool? IsActive);
public sealed record ReplaceRoles([Required] string[] Roles);
public sealed record NewPassword([Required, MaxLength(256)] string Password);
public sealed record CurrentUser(string Id, string Email, string DisplayName, string[] Roles);
public sealed record UserDetails(string Id, string Email, string DisplayName, string[] Roles, bool IsActive);
public sealed record UserPage(UserDetails[] Items, int Page, int PageSize, int TotalCount);

public interface IAccounts
{
    Task BootstrapAsync(string email, string password, CancellationToken ct);
    Task LoginAsync(Login input);
    Task LogoutAsync();
    Task<CurrentUser> MeAsync(ClaimsPrincipal actor);
    Task<UserPage> ListAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<UserDetails> GetAsync(string id);
    Task<UserDetails> CreateAsync(ClaimsPrincipal actor, CreateUser input, CancellationToken ct);
    Task ChangeAsync(ClaimsPrincipal actor, string id, AccountChange change, CancellationToken ct);
}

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
