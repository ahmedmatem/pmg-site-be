using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class DocumentMapping : IEntityTypeConfiguration<SchoolDocument>
{
    public void Configure(EntityTypeBuilder<SchoolDocument> item)
    {
        item.ToTable("SchoolDocuments");
        item.Property(a => a.Version).IsConcurrencyToken();
        item.HasIndex(a => a.Status);
        item.HasIndex(a => new { a.PublishedAt, a.Id });
        item.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.EditorId).OnDelete(DeleteBehavior.Restrict);
        item.HasMany<DocumentChange>().WithOne().HasForeignKey(e => e.DocumentId);
        item.OwnsOne(a => a.Working, Content);
        item.OwnsOne(a => a.Live, Content);
    }

    private static void Content(OwnedNavigationBuilder<SchoolDocument, DocumentContent> content)
    {
        content.Property(c => c.Title).HasMaxLength(200);
        content.Property(c => c.Summary).HasMaxLength(500);
        content.HasOne(c => c.File).WithMany().HasForeignKey(c => c.UploadedFileId).OnDelete(DeleteBehavior.Restrict);
        content.HasOne(c => c.Category).WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
