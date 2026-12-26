using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Pmg.Infrastructure;

internal sealed class UserMapping : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> user)
    {
        user.HasIndex(x => x.NormalizedEmail).IsUnique();
        user.Property(x => x.NormalizedEmail).IsRequired();
        user.Property(x => x.Email).IsRequired();
        user.Property(x => x.DisplayName).HasMaxLength(120);
    }
}
