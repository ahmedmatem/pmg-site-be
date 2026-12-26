using Microsoft.AspNetCore.Identity;

namespace Pmg.Infrastructure;

public sealed class ApplicationUser : IdentityUser
{
    public required string DisplayName { get; set; }
    public bool IsActive { get; set; } = true;
}
