using System.ComponentModel.DataAnnotations;

namespace Pmg.Application;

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
