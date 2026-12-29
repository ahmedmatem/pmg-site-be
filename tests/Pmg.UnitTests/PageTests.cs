using Pmg.Application;
using Pmg.Domain;
using Xunit;

namespace Pmg.UnitTests;

public sealed class PageTests
{
    [Fact]
    public void TextAndStableSlug()
    {
        var input = new PageInput("  Щастие ", " Summary ", " Body ", " SEO ");
        var content = PageRules.Content(input);
        Assert.Equal("shtastie", NewsRules.Slug(content.Title));
        Assert.Equal("SEO", content.SeoTitle);
        Assert.Throws<PageError>(() => PageRules.Content(input with { Text = "<b>" }));
        Assert.Throws<PageError>(() => PageRules.Content(input with { Summary = "a\0" }));
        Assert.Throws<PageError>(() => PageRules.Content(input with { SeoDescription = new string('a', 501) }));
        Assert.Throws<PageError>(() => PageRules.Content(input with { Text = new string('a', 50001) }));
    }

    [Fact]
    public void ReviewAndOwnership()
    {
        var editor = new PageActor("editor", false, false);
        var publisher = new PageActor("publisher", true, false);
        Assert.False(editor.CanChange(editor.Id, PageAction.Publish));
        Assert.False(publisher.CanChange(editor.Id, PageAction.Edit));
        Assert.True(publisher.CanChange(editor.Id, PageAction.Publish));
        var page = new SchoolPage("test", editor.Id, PageRules.Content(new("Test", "Summary", "Body")));
        Assert.Throws<InvalidPageTransition>(() => page.Apply(PageAction.Publish, publisher.Id));
        page.Apply(PageAction.Submit, editor.Id);
        Assert.Throws<InvalidPageTransition>(() => page.Apply(PageAction.Return, publisher.Id));
        page.Apply(PageAction.Publish, publisher.Id);
        page.Apply(PageAction.Draft, editor.Id);
        page.Apply(PageAction.Edit, editor.Id, page.Working with { Title = "New" });
        Assert.Equal("Test", page.Live!.Title);
        Assert.Equal("test", page.Slug);
        page.Apply(PageAction.Archive, publisher.Id);
        Assert.Throws<InvalidPageTransition>(() => page.Apply(PageAction.Submit, editor.Id));
    }

    [Fact]
    public void HierarchyRejectsMissingParentsAndLoops()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var graph = new Dictionary<Guid, Guid?> { [a] = null, [b] = a };
        Assert.True(PageHierarchy.Allows(b, a, graph));
        Assert.False(PageHierarchy.Allows(a, b, graph));
        Assert.False(PageHierarchy.Allows(a, a, graph));
        Assert.False(PageHierarchy.Allows(b, Guid.NewGuid(), graph));
    }

    [Fact]
    public void MenuLimits()
    {
        var a = new MenuItem(Guid.NewGuid(), null, null, "Label", 0);
        var b = a with { Id = Guid.NewGuid(), ParentId = a.Id };
        var c = b with { Id = Guid.NewGuid(), ParentId = b.Id };
        Assert.Equal(3, PageRules.Menu([a, b, c]).Length);
        Assert.Throws<PageError>(() => PageRules.Menu([a, a]));
        Assert.Throws<PageError>(() => PageRules.Menu([a with { ParentId = b.Id }, b]));
        Assert.Throws<PageError>(() => PageRules.Menu([b]));
        Assert.Throws<PageError>(() => PageRules.Menu([a with { Order = -1 }]));
        Assert.Throws<PageError>(() => PageRules.Menu([a with { Label = new string('x', 121) }]));
        var many = Enumerable.Range(0, 101).Select(_ => a with { Id = Guid.NewGuid() }).ToArray();
        Assert.Equal(100, PageRules.Menu(many[..100]).Length);
        Assert.Throws<PageError>(() => PageRules.Menu(many));
    }
}
