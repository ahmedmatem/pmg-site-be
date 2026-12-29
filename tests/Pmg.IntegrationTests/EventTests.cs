using System.Net.Http.Json;
using Pmg.Application;
using Xunit;
using static System.Net.HttpStatusCode;

namespace Pmg.IntegrationTests;

public sealed class EventTests : PostgresApi
{
    private const string Event = "/api/v1/events";
    private const string Desk = "/api/v1/admin/events";

    private static async Task<T> CreatedAs<T>(HttpResponseMessage response)
    {
        Assert.Equal(Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<EventInput> Input(HttpClient admin)
    {
        var category = await CreatedAs<CategoryDto>(await admin.PostAsJsonAsync(Desk + "/categories",
            new CategoryInput("Училищен живот")));
        return new("Щастлив ден", "Резюме", "Първи текст", category.Id, "Зала",
            "2027-03-28T02:30:00+02:00", "2027-03-28T04:30:00+03:00");
    }

    private static async Task<EventEditorialDetail> Move(HttpClient client, EventEditorialDetail item, string action)
    {
        var url = $"{Desk}/{item.Id}";
        var result = await client.PostAsJsonAsync($"{url}/{action}", new { item.Version, comment = "private note" });
        Assert.Equal(NoContent, result.StatusCode);
        return (await client.GetFromJsonAsync<EventEditorialDetail>(url))!;
    }

    [PostgresFact]
    public async Task ReviewAndRepublishKeepPublicVersionSeparate()
    {
        using var visitor = Client();
        using var admin = await SignedIn();
        var input = await Input(admin);
        var author = await Create(admin, "writer@example.invalid", "Editor");
        var reviewer = await Create(admin, "review@example.invalid", "Publisher");
        using var editor = await SignedIn(author.Email);
        using var publisher = await SignedIn(reviewer.Email);
        var item = await CreatedAs<EventEditorialDetail>(await editor.PostAsJsonAsync(Desk, input));
        var page = $"{Event}/{item.Id}";
        var url = $"{Desk}/{item.Id}";
        Assert.Equal(NotFound, (await visitor.GetAsync(page)).StatusCode);
        Assert.Empty((await visitor.GetFromJsonAsync<EventPage<EventItem>>(Event))!.Items);
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync(url + "/publish", new { item.Version })).StatusCode);
        Assert.Equal(Forbidden, (await publisher.PutAsJsonAsync(url, new EditEvent(item.Version, input))).StatusCode);
        item = await Move(editor, item, "submit");
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync(url + "/publish", new { item.Version })).StatusCode);
        Assert.Equal(BadRequest, (await publisher.PostAsJsonAsync(url + "/return", new { item.Version })).StatusCode);
        item = await Move(publisher, item, "return");
        Assert.Equal("private note", item.ReturnComment);
        item = await Move(editor, item, "submit");
        item = await Move(publisher, item, "publish");
        Assert.DoesNotContain("private note", await visitor.GetStringAsync(page));
        Assert.DoesNotContain("authorId", await visitor.GetStringAsync(page));
        item = await Move(editor, item, "draft");
        var edit = input with { Title = "Промяна", Text = "Нов текст", Start = "2027-03-28T01:15Z" };
        Assert.Equal(NoContent, (await editor.PutAsJsonAsync(url, new EditEvent(item.Version, edit))).StatusCode);
        item = (await editor.GetFromJsonAsync<EventEditorialDetail>(url))!;
        Assert.Equal(input.Text, (await visitor.GetFromJsonAsync<EventDetail>(page))!.Text);
        item = await Move(editor, item, "submit");
        Assert.Equal(input.Title, Assert.Single((await visitor.GetFromJsonAsync<EventPage<EventItem>>(Event))!.Items).Title);
        item = await Move(admin, item, "publish");
        Assert.Equal(edit.Text, (await visitor.GetFromJsonAsync<EventDetail>(page))!.Text);
        await Move(publisher, item, "archive");
        Assert.Equal(NotFound, (await visitor.GetAsync(page)).StatusCode);
    }

    [PostgresFact]
    public async Task OwnershipCsrfAndConcurrentEdits()
    {
        using var visitor = Client();
        using var admin = await SignedIn();
        var input = await Input(admin);
        using var editor = await SignedIn((await Create(admin, "editor@example.invalid", "Editor")).Email);
        var item = await CreatedAs<EventEditorialDetail>(await admin.PostAsJsonAsync(Desk, input));
        var url = $"{Desk}/{item.Id}";
        Assert.Equal(Unauthorized, (await visitor.GetAsync(Desk)).StatusCode);
        Assert.Equal(NotFound, (await editor.GetAsync(url)).StatusCode);
        Assert.Empty((await editor.GetFromJsonAsync<EventPage<EventEditorialItem>>(Desk))!.Items);
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync(Desk + "/categories", new CategoryInput("Other"))).StatusCode);
        var update = new EditEvent(item.Version, input with { Title = "Ново" });
        Assert.Equal(Forbidden, (await editor.PutAsJsonAsync(url, update)).StatusCode);
        var results = await Task.WhenAll(admin.PutAsJsonAsync(url, update), admin.PutAsJsonAsync(url, update));
        Assert.Single(results, r => r.StatusCode == NoContent);
        Assert.Single(results, r => r.StatusCode == Conflict);
        Assert.Equal(Conflict, (await admin.PutAsJsonAsync(url, update)).StatusCode);
        Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, input with { Text = "<script>" })).StatusCode);
        admin.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, input)).StatusCode);
        admin.DefaultRequestHeaders.Add("X-XSRF-TOKEN", "bad");
        Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, input)).StatusCode);
    }

    [PostgresFact]
    public async Task CalendarBoundariesCategoriesAndStablePaging()
    {
        using var admin = await SignedIn();
        using var visitor = Client();
        var input = await Input(admin);
        var category = Assert.Single((await visitor.GetFromJsonAsync<CategoryDto[]>(Event + "/categories"))!);
        foreach (var bad in new[] { "2027-03-28T02:30:00", "2027-03-30T00:00Z", input.End })
            Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, input with { Start = bad })).StatusCode);
        foreach (var query in new[] { "from=2027-01-01", "page=0", "pageSize=101",
            "from=2027-01-01T00:00Z&to=2028-01-03T00:00Z", "from=2027-03-28T01:00Z&to=2027-03-28T01:00Z" })
            Assert.Equal(BadRequest, (await visitor.GetAsync(Event + "?" + query)).StatusCode);

        var ids = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            var draft = await CreatedAs<EventEditorialDetail>(await admin.PostAsJsonAsync(Desk, input));
            ids.Add(draft.Id);
            await Move(admin, await Move(admin, draft, "submit"), "publish");
        }
        async Task<EventPage<EventItem>> List(string query) =>
            (await visitor.GetFromJsonAsync<EventPage<EventItem>>(Event + "?" + query))!;
        var range = "from=2027-03-28T04:00:00%2B03:00&to=2027-03-28T04:30:00%2B03:00";
        var page = await List(range + "&category=" + category.Slug + "&pageSize=1");
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(ids.Min(), Assert.Single(page.Items).Id);
        Assert.Equal(ids.Max(), Assert.Single((await List(range + "&pageSize=1&page=2")).Items).Id);
        Assert.Equal(EventRules.Instant(input.Start), page.Items[0].Start);
        Assert.Empty((await List("category=other")).Items);
        Assert.Empty((await List("to=2027-03-28T00:30Z")).Items);
        Assert.Empty((await List("from=2027-03-28T01:30Z")).Items);
        Assert.Equal(2, (await List("from=2027-03-28T01:00Z")).TotalCount);
        Assert.Equal(OK, (await admin.PutAsJsonAsync($"{Desk}/categories/{category.Id}",
            new CategoryInput(category.Name, false))).StatusCode);
        Assert.Empty((await visitor.GetFromJsonAsync<CategoryDto[]>(Event + "/categories"))!);
        Assert.Equal(2, (await List("category=" + category.Slug)).TotalCount);
        Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, input)).StatusCode);
    }
}
