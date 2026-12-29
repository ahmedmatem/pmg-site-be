using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class EventMapping : IEntityTypeConfiguration<SchoolEvent>
{
    public void Configure(EntityTypeBuilder<SchoolEvent> item)
    {
        item.ToTable("SchoolEvents", table =>
        {
            table.HasCheckConstraint("CK_Event_Working", """ "Working_End" > "Working_Start" """);
            table.HasCheckConstraint("CK_Event_Live", """ "Live_End" > "Live_Start" """);
        });
        item.Property(a => a.Version).IsConcurrencyToken();
        item.HasIndex(a => a.Status);
        item.HasIndex(a => new { a.PublishedAt, a.Id });
        item.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.EditorId).OnDelete(DeleteBehavior.Restrict);
        item.HasMany<EventChange>().WithOne().HasForeignKey(e => e.EventId);
        item.OwnsOne(a => a.Working, Content);
        item.OwnsOne(a => a.Live, Content);
    }

    private static void Content(OwnedNavigationBuilder<SchoolEvent, EventContent> content)
    {
        content.Property(c => c.Title).HasMaxLength(200);
        content.Property(c => c.Summary).HasMaxLength(500);
        content.Property(c => c.Text).HasMaxLength(50000);
        content.Property(c => c.Location).HasMaxLength(200);
        content.HasOne(c => c.Category).WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
        content.Property(c => c.Start).HasColumnType("timestamp with time zone");
        content.Property(c => c.End).HasColumnType("timestamp with time zone");
        content.HasIndex("Start", "SchoolEventId");
        content.HasIndex(c => c.End);
    }
}
