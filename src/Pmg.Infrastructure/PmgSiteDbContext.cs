using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pmg.Application;

namespace Pmg.Infrastructure;

public sealed class ApplicationUser : IdentityUser
{
    public required string DisplayName { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PmgSiteDbContext(DbContextOptions<PmgSiteDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IDatabaseReadiness
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        var user = builder.Entity<ApplicationUser>();
        user.HasIndex(x => x.NormalizedEmail).IsUnique();
        user.Property(x => x.NormalizedEmail).IsRequired();
        user.Property(x => x.Email).IsRequired();
        user.Property(x => x.DisplayName).HasMaxLength(120);
    }

    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
        Database.CanConnectAsync(cancellationToken);
}
