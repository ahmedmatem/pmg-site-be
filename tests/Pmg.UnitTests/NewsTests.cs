using Pmg.Application;
using Pmg.Domain;
using Xunit;

namespace Pmg.UnitTests;

public sealed class NewsTests
{
    [Theory]
    [InlineData("  Училищен живот! ", "uchilishten-zhivot")]
    [InlineData("Първи учебен ден", "parvi-ucheben-den")]
    [InlineData("Categories", "categories-news")]
    [InlineData("...", "news")]
    public void SlugsAreSafe(string title, string slug) => Assert.Equal(slug, NewsRules.Slug(title));

    [Fact]
    public void ReviewRequiresSubmissionAndReturnReason()
    {
        var content = new NewsContent("Title", "Summary", "Text", Guid.NewGuid(), null, null);
        var article = new NewsArticle("title", "author", content);
        Assert.Throws<InvalidNewsTransition>(() => article.Apply(NewsAction.Publish, "publisher"));
        article.Apply(NewsAction.Submit, "author");
        Assert.Throws<InvalidNewsTransition>(() => article.Apply(NewsAction.Return, "publisher"));
        Assert.Throws<InvalidNewsTransition>(() => article.Apply(NewsAction.Edit, "author", content));
        var entry = article.Apply(NewsAction.Return, "publisher", comment: "Correct title");
        Assert.Equal("publisher", entry.ActorId);
        Assert.Equal(article.UpdatedAt, entry.At);
        Assert.Equal(NewsStatus.Draft, article.Status);
    }

    [Fact]
    public void DraftDoesNotReplacePublishedContent()
    {
        var content = new NewsContent("Title", "Summary", "Text", Guid.NewGuid(), null, null);
        var article = new NewsArticle("title", "author", content);
        article.Apply(NewsAction.Submit, "author");
        article.Apply(NewsAction.Publish, "publisher");
        article.Apply(NewsAction.Draft, "author");
        article.Apply(NewsAction.Edit, "author", content with { Text = "Private" });
        Assert.Equal("Text", article.Live!.Text);
        article.Apply(NewsAction.Archive, "publisher");
        Assert.Throws<InvalidNewsTransition>(() => article.Apply(NewsAction.Submit, "author"));
    }
}
