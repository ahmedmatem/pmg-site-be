using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class PageMapping : IEntityTypeConfiguration<SchoolPage>
{
    public void Configure(EntityTypeBuilder<SchoolPage> item)
    {
        item.ToTable("SchoolPages", table =>
        {
            table.HasCheckConstraint("CK_Page_Working", """ "Working_ParentId" <> "Id" """);
            table.HasCheckConstraint("CK_Page_Live", """ "Live_ParentId" <> "Id" """);
        });
        item.Property(p => p.Slug).HasMaxLength(160);
        item.HasIndex(p => p.Slug).IsUnique();
        item.Property(a => a.Version).IsConcurrencyToken();
        item.HasIndex(a => a.Status);
        item.HasIndex(a => new { a.PublishedAt, a.Id });
        item.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.EditorId).OnDelete(DeleteBehavior.Restrict);
        item.HasMany<PageChange>().WithOne().HasForeignKey(e => e.PageId);
        item.OwnsOne(a => a.Working, Content);
        item.OwnsOne(a => a.Live, Content);
    }

    private static void Content(OwnedNavigationBuilder<SchoolPage, PageContent> content)
    {
        content.Property(c => c.Title).HasMaxLength(200);
        content.Property(c => c.Summary).HasMaxLength(500);
        content.Property(c => c.Text).HasMaxLength(50000);
        content.Property(c => c.SeoTitle).HasMaxLength(200);
        content.Property(c => c.SeoDescription).HasMaxLength(500);
        content.HasOne<SchoolPage>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
        content.HasIndex("ParentId", "Order", "SchoolPageId");
    }
}
