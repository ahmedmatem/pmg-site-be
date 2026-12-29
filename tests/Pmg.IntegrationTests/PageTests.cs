using System.Net.Http.Json;
using Pmg.Application;
using Xunit;
using static System.Net.HttpStatusCode;

namespace Pmg.IntegrationTests;

public sealed class PageTests : PostgresApi
{
    private const string Desk = "/api/v1/admin/pages";
    private const string Pages = "/api/v1/pages";
    private const string Menu = "/api/v1/admin/navigation";
    private const string PublicMenu = "/api/v1/navigation";

    private static async Task<PageEditorialDetail> New(HttpClient client, string title, Guid? parent = null)
    {
        var response = await client.PostAsJsonAsync(Desk, new PageInput(title, " Summary ", "Body", "SEO", null, parent));
        Assert.Equal(Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PageEditorialDetail>())!;
    }

    private static Task<HttpResponseMessage> Edit(HttpClient client, PageEditorialDetail p, Guid? parent) =>
        client.PutAsJsonAsync($"{Desk}/{p.Id}", new EditPage(p.Version,
            p.Content with { ParentId = parent, Title = "Revised", SeoTitle = "secret", Order = 7 }));

    private static async Task<PageEditorialDetail> Move(HttpClient client, PageEditorialDetail p, params string[] actions)
    {
        var url = $"{Desk}/{p.Id}";
        foreach (var action in actions)
        {
            if (action != "reload")
                Assert.Equal(NoContent, (await client.PostAsJsonAsync($"{url}/{action}", new { p.Version, comment = "note" })).StatusCode);
            p = (await client.GetFromJsonAsync<PageEditorialDetail>(url))!;
        }
        return p;
    }

    [PostgresFact]
    public async Task RolesVersionsAndCsrf()
    {
        using var visitor = Client();
        using var admin = await SignedIn();
        using var editor = await SignedIn((await Create(admin, "ed@example.invalid", "Editor")).Email);
        using var publisher = await SignedIn((await Create(admin, "pub@example.invalid", "Publisher")).Email);
        var p = await New(editor, "Test");
        Assert.Equal(Unauthorized, (await visitor.GetAsync(Desk)).StatusCode);
        Assert.Equal(Forbidden, (await publisher.GetAsync(Menu)).StatusCode);
        Assert.Equal(Forbidden, (await Edit(publisher, p, null)).StatusCode);
        Assert.Equal(NotFound, (await editor.GetAsync($"{Desk}/{(await New(admin, "Other")).Id}")).StatusCode);
        Assert.Single((await editor.GetFromJsonAsync<PageResult<PageEditorialItem>>(Desk))!.Items);
        Assert.Equal(BadRequest, (await editor.PostAsJsonAsync(Desk, p.Content with { SeoTitle = "<b>" })).StatusCode);
        Assert.Equal(Conflict, (await Edit(editor, p, p.Id)).StatusCode);
        Assert.Equal(Conflict, (await editor.PostAsJsonAsync($"{Desk}/{p.Id}/draft", new { p.Version })).StatusCode);
        var edits = await Task.WhenAll(Edit(editor, p, null), Edit(editor, p, null));
        Assert.Single(edits, x => x.StatusCode == NoContent);
        Assert.Single(edits, x => x.StatusCode == Conflict);
        p = await Move(editor, p, "reload", "submit");
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync($"{Desk}/{p.Id}/publish", new { p.Version })).StatusCode);
        p = await Move(publisher, p, "return");
        Assert.Equal("note", p.ReturnComment);
        await Move(publisher, await Move(editor, p, "submit"), "publish");
        Assert.DoesNotContain("authorId", await visitor.GetStringAsync($"{Pages}/{p.Slug}"));
        admin.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, p.Content)).StatusCode);
    }

    [PostgresFact]
    public async Task ConcurrentMovesAndSlugs()
    {
        using var admin = await SignedIn();
        var pair = await Task.WhenAll(New(admin, "История"), New(admin, "История"));
        Assert.Equal(new[] { "istoriya", "istoriya-2" }, pair.Select(p => p.Slug).Order());
        var moves = await Task.WhenAll(Edit(admin, pair[0], pair[1].Id), Edit(admin, pair[1], pair[0].Id));
        Assert.Single(moves, r => r.StatusCode == NoContent);
        Assert.Single(moves, r => r.StatusCode == Conflict);
        var saved = await Task.WhenAll(pair.Select(p => Move(admin, p, "reload")));
        Assert.Single(saved, p => p.Content.ParentId == null);
        Assert.Single(saved, p => p.Content.ParentId != null);
    }

    [PostgresFact]
    public async Task WorkingAndLiveGraphsAreIndependent()
    {
        using var admin = await SignedIn();
        using var visitor = Client();
        var root = await New(admin, "Root");
        var child = await Move(admin, await New(admin, "Child", root.Id), "submit");
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync($"{Desk}/{child.Id}/publish", new { child.Version })).StatusCode);
        root = await Move(admin, root, "submit", "publish");
        child = await Move(admin, child, "publish");
        var other = await Move(admin, await New(admin, "Other", root.Id), "submit", "publish");
        var filter = $"{Pages}?parent={root.Id}&pageSize=1";
        var first = (await visitor.GetFromJsonAsync<PageResult<PageItem>>(filter))!;
        Assert.Equal(2, first.TotalCount);
        Assert.Equal(new[] { child.Id, other.Id }.Order(), new[] { first.Items.Single().Id,
            (await visitor.GetFromJsonAsync<PageResult<PageItem>>(filter + "&page=2"))!.Items.Single().Id });
        child = await Move(admin, child, "draft");
        Assert.Equal(NoContent, (await Edit(admin, child, null)).StatusCode);
        child = await Move(admin, child, "reload", "submit");
        root = await Move(admin, root, "draft");
        Assert.Equal(NoContent, (await Edit(admin, root, child.Id)).StatusCode);
        root = await Move(admin, root, "reload", "submit");
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync($"{Desk}/{root.Id}/publish", new { root.Version })).StatusCode);
        var before = (await visitor.GetFromJsonAsync<PageDetail>(Pages + "/child"))!;
        Assert.Equal("root", before.ParentSlug);
        Assert.Equal("SEO", before.SeoTitle);
        Assert.Equal(0, before.Order);
        child = await Move(admin, child, "publish");
        await Move(admin, root, "publish");
        var after = (await visitor.GetFromJsonAsync<PageDetail>(Pages + "/child"))!;
        Assert.Null(after.ParentId);
        Assert.Equal("secret", after.SeoTitle);
        Assert.Equal(7, after.Order);
        await Move(admin, child, "archive");
        Assert.Equal(NotFound, (await visitor.GetAsync(Pages + "/other")).StatusCode);
        Assert.Empty((await visitor.GetFromJsonAsync<PageResult<PageItem>>(Pages))!.Items);
        Assert.Equal("Published", (await Move(admin, other, "reload")).Status);
        other = await Move(admin, other, "draft");
        Assert.Equal(NoContent, (await Edit(admin, other, null)).StatusCode);
        await Move(admin, other, "reload", "submit", "publish");
        Assert.Equal(OK, (await visitor.GetAsync(Pages + "/other")).StatusCode);
    }

    [PostgresFact]
    public async Task MenuSnapshotsAndAtomicValidation()
    {
        using var admin = await SignedIn();
        using var visitor = Client();
        var p = await Move(admin, await New(admin, "Page"), "submit", "publish");
        var root = new MenuItem(Guid.NewGuid(), null, p.Id, "Link", 0);
        var group = new MenuItem(Guid.NewGuid(), root.Id, null, "Group", 0);
        var third = group with { Id = Guid.NewGuid(), ParentId = group.Id };
        var fourth = group with { Id = Guid.NewGuid(), ParentId = third.Id };
        var draft = (await admin.GetFromJsonAsync<MenuDraft>(Menu))!;
        var external = new { draft.Version, items = new[] { new { root.Id, root.Label, root.Order, url = "https://example.invalid" } } };
        Assert.Equal(BadRequest, (await admin.PutAsJsonAsync(Menu, external)).StatusCode);
        Assert.Equal(BadRequest, (await admin.PutAsJsonAsync(Menu, draft with { Items = [root, root] })).StatusCode);
        var input = new MenuDraft(draft.Version, [root, group, third]);
        var writes = await Task.WhenAll(admin.PutAsJsonAsync(Menu, input), admin.PutAsJsonAsync(Menu, input));
        draft = (await Assert.Single(writes, r => r.StatusCode == OK).Content.ReadFromJsonAsync<MenuDraft>())!;
        Assert.Single(writes, r => r.StatusCode == Conflict);
        Assert.Empty((await visitor.GetFromJsonAsync<MenuNode[]>(PublicMenu))!);
        Assert.Equal(BadRequest, (await admin.PutAsJsonAsync(Menu, draft with { Items = [root, group, third, fourth] })).StatusCode);
        Assert.Equal(draft.Version, (await admin.GetFromJsonAsync<MenuDraft>(Menu))!.Version);
        var publish = Menu + "/publish";
        var result = await admin.PostAsJsonAsync(publish, new { draft.Version });
        Assert.Equal(OK, result.StatusCode);
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync(publish, new { draft.Version })).StatusCode);
        var visible = Assert.Single((await visitor.GetFromJsonAsync<MenuNode[]>(PublicMenu))!);
        Assert.Equal("page", visible.Slug);
        Assert.Single(visible.Children.Single().Children);
        draft = (await admin.GetFromJsonAsync<MenuDraft>(Menu))!;
        Assert.Equal(OK, (await admin.PutAsJsonAsync(Menu, draft with { Items = [root with { Label = "Changed" }] })).StatusCode);
        Assert.DoesNotContain("Changed", await visitor.GetStringAsync(PublicMenu));
        await Move(admin, p, "archive");
        Assert.Empty((await visitor.GetFromJsonAsync<MenuNode[]>(PublicMenu))!);
        draft = (await admin.GetFromJsonAsync<MenuDraft>(Menu))!;
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync(publish, new { draft.Version })).StatusCode);
        Assert.Equal(draft.Version, (await admin.GetFromJsonAsync<MenuDraft>(Menu))!.Version);
    }
}
