using Pmg.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pmg.Application;

namespace Pmg.Infrastructure;

public sealed class PmgSiteDbContext(DbContextOptions<PmgSiteDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IDatabaseReadiness
{
    public DbSet<SchoolPage> SchoolPages => Set<SchoolPage>();
    public DbSet<PageChange> PageChanges => Set<PageChange>();
    public DbSet<MainMenu> Menus => Set<MainMenu>();
    public DbSet<DocumentFile> DocumentFiles => Set<DocumentFile>();
    public DbSet<SchoolDocument> SchoolDocuments => Set<SchoolDocument>();
    public DbSet<DocumentCategory> DocumentCategories => Set<DocumentCategory>();
    public DbSet<DocumentChange> DocumentChanges => Set<DocumentChange>();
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
        builder.ApplyConfiguration(new PageMapping());
        builder.Entity<PageChange>().Property(e => e.Comment).HasMaxLength(1000);
        builder.Entity<PageChange>().HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);
        var menu = builder.Entity<MainMenu>();
        menu.ToTable("Menus", t => t.HasCheckConstraint("CK_MainMenu", """ "Id" = 1 """));
        menu.Property(m => m.Version).IsConcurrencyToken();
        menu.Property(m => m.Working).HasColumnType("jsonb");
        menu.Property(m => m.Live).HasColumnType("jsonb");
        menu.HasData(new MainMenu { Version = Guid.Parse("dc03eaed-b282-427a-b4e8-a4bf900c05a0") });
        builder.ApplyConfiguration(new DocumentMapping());
        builder.Entity<DocumentCategory>().HasIndex(c => c.Slug).IsUnique();
        builder.Entity<DocumentCategory>().Property(c => c.Slug).HasMaxLength(160);
        builder.Entity<DocumentCategory>().Property(c => c.Name).HasMaxLength(80);
        builder.Entity<DocumentChange>().Property(e => e.Comment).HasMaxLength(1000);
        builder.Entity<DocumentChange>().HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<DocumentChange>().HasOne<DocumentFile>().WithMany().HasForeignKey(c => c.FileId).OnDelete(DeleteBehavior.Restrict);
        var file = builder.Entity<DocumentFile>();
        file.Property(f => f.StorageKey).HasMaxLength(80);
        file.Property(f => f.Name).HasMaxLength(180);
        file.Property(f => f.ContentType).HasMaxLength(120);
        file.Property(f => f.Sha256).HasMaxLength(64);
        file.HasIndex(f => f.StorageKey).IsUnique();
        file.HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.OwnerId).OnDelete(DeleteBehavior.Restrict);
        file.ToTable("DocumentFiles", t => t.HasCheckConstraint("CK_DocumentFile",
            """ "Size" BETWEEN 1 AND 20971520 AND length("Sha256") = 64 """));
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
