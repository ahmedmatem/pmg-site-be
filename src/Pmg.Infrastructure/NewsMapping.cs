using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class NewsMapping : IEntityTypeConfiguration<NewsArticle>
{
    public void Configure(EntityTypeBuilder<NewsArticle> article)
    {
        article.HasIndex(a => a.Slug).IsUnique();
        article.Property(a => a.Slug).HasMaxLength(160);
        article.Property(a => a.Version).IsConcurrencyToken();
        article.HasIndex(a => a.Status);
        article.HasIndex(a => new { a.PublishedAt, a.Id });
        article.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Restrict);
        article.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.EditorId).OnDelete(DeleteBehavior.Restrict);
        article.HasMany<NewsEvent>().WithOne().HasForeignKey(e => e.ArticleId);
        article.OwnsOne(a => a.Working, Content);
        article.OwnsOne(a => a.Live, Content);
    }

    private static void Content(OwnedNavigationBuilder<NewsArticle, NewsContent> content)
    {
        content.Property(c => c.Title).HasMaxLength(200);
        content.Property(c => c.Summary).HasMaxLength(500);
        content.Property(c => c.Text).HasMaxLength(50000);
        content.Property(c => c.Alt).HasMaxLength(200);
        content.HasOne(c => c.Category).WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
        content.HasOne<NewsImage>().WithMany().HasForeignKey(c => c.CoverId).OnDelete(DeleteBehavior.Restrict);
    }
}
