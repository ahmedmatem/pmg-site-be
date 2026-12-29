using Pmg.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pmg.Application;

namespace Pmg.Infrastructure;

public sealed class PmgSiteDbContext(DbContextOptions<PmgSiteDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IDatabaseReadiness
{
    public DbSet<SchoolEvent> SchoolEvents => Set<SchoolEvent>();
    public DbSet<EventCategory> EventCategories => Set<EventCategory>();
    public DbSet<EventChange> EventChanges => Set<EventChange>();
    public DbSet<NewsArticle> Articles => Set<NewsArticle>();
    public DbSet<NewsCategory> Categories => Set<NewsCategory>();
    public DbSet<NewsEvent> NewsEvents => Set<NewsEvent>();
    public DbSet<NewsImage> NewsImages => Set<NewsImage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfiguration(new EventMapping());
        builder.Entity<EventCategory>().HasIndex(c => c.Slug).IsUnique();
        builder.Entity<EventCategory>().Property(c => c.Slug).HasMaxLength(160);
        builder.Entity<EventCategory>().Property(c => c.Name).HasMaxLength(80);
        builder.Entity<EventChange>().Property(e => e.Comment).HasMaxLength(1000);
        builder.Entity<EventChange>().HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.ApplyConfiguration(new NewsMapping());
        var category = builder.Entity<NewsCategory>();
        category.HasIndex(c => c.Slug).IsUnique();
        category.Property(c => c.Name).HasMaxLength(80);
        category.Property(c => c.Slug).HasMaxLength(160);
        builder.Entity<NewsImage>().Property(i => i.StorageKey).HasMaxLength(200);
        builder.Entity<NewsImage>().HasIndex(i => i.StorageKey).IsUnique();
        builder.Entity<NewsImage>().HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<NewsEvent>().Property(e => e.Comment).HasMaxLength(1000);
        builder.Entity<NewsEvent>().HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.ApplyConfiguration(new UserMapping());
    }

    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
        Database.CanConnectAsync(cancellationToken);
}
