using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pmg.Infrastructure;
using System.Net.Http.Json;
using Pmg.Application;
using SkiaSharp;
using Xunit;
using static System.Net.HttpStatusCode;

namespace Pmg.IntegrationTests;

public sealed class NewsTests : PostgresApi
{
    private const string News = "/api/v1/news";
    private const string Desk = "/api/v1/admin/news";

    private static async Task<T> CreatedAs<T>(HttpResponseMessage response)
    {
        Assert.Equal(Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<NewsInput> Input(HttpClient admin)
    {
        var category = await CreatedAs<CategoryDto>(await admin.PostAsJsonAsync(Desk + "/categories",
            new CategoryInput("Училищен живот")));
        return new("Щастлив ден", "Резюме", "Първи текст", category.Id);
    }

    private static async Task<EditorialDetail> Move(HttpClient client, EditorialDetail item, string action)
    {
        var url = $"{Desk}/{item.Id}";
        var result = await client.PostAsJsonAsync($"{url}/{action}", new { item.Version, comment = "private note" });
        Assert.Equal(NoContent, result.StatusCode);
        return (await client.GetFromJsonAsync<EditorialDetail>(url))!;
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
        var item = await CreatedAs<EditorialDetail>(await editor.PostAsJsonAsync(Desk, input));
        var page = $"{News}/{item.Slug}";
        var url = $"{Desk}/{item.Id}";
        Assert.Equal(NotFound, (await visitor.GetAsync(page)).StatusCode);
        Assert.Empty((await visitor.GetFromJsonAsync<NewsPage<NewsItem>>(News))!.Items);
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync(url + "/publish", new { item.Version })).StatusCode);
        item = await Move(editor, item, "submit");
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync(url + "/publish", new { item.Version })).StatusCode);
        item = await Move(publisher, item, "return");
        Assert.Equal("private note", item.ReturnComment);
        item = await Move(editor, item, "submit");
        item = await Move(publisher, item, "publish");
        Assert.DoesNotContain("private note", await visitor.GetStringAsync(page));
        item = await Move(editor, item, "draft");
        var edit = input with { Title = "Промяна", Text = "Нов текст" };
        Assert.Equal(NoContent, (await editor.PutAsJsonAsync(url, new EditNews(item.Version, edit))).StatusCode);
        item = (await editor.GetFromJsonAsync<EditorialDetail>(url))!;
        Assert.Equal(input.Text, (await visitor.GetFromJsonAsync<NewsDetail>(page))!.Text);
        item = await Move(editor, item, "submit");
        Assert.Equal(input.Title, Assert.Single((await visitor.GetFromJsonAsync<NewsPage<NewsItem>>(News))!.Items).Title);
        item = await Move(admin, item, "publish");
        Assert.Equal(edit.Text, (await visitor.GetFromJsonAsync<NewsDetail>(page))!.Text);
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
        var item = await CreatedAs<EditorialDetail>(await admin.PostAsJsonAsync(Desk, input));
        var url = $"{Desk}/{item.Id}";
        Assert.Equal(Unauthorized, (await visitor.GetAsync(Desk)).StatusCode);
        Assert.Equal(NotFound, (await editor.GetAsync(url)).StatusCode);
        Assert.Empty((await editor.GetFromJsonAsync<NewsPage<EditorialItem>>(Desk))!.Items);
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync(Desk + "/categories", new CategoryInput("Other"))).StatusCode);
        var update = new EditNews(item.Version, input with { Title = "Ново" });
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
    public async Task FiltersCollisionAndCategoryDeactivation()
    {
        using var admin = await SignedIn();
        var input = await Input(admin);
        var one = await CreatedAs<EditorialDetail>(await admin.PostAsJsonAsync(Desk, input));
        var two = await CreatedAs<EditorialDetail>(await admin.PostAsJsonAsync(Desk, input));
        Assert.Equal("shtastliv-den-2", two.Slug);
        foreach (var article in new[] { one, two })
            await Move(admin, await Move(admin, article, "submit"), "publish");
        var first = await admin.GetFromJsonAsync<NewsPage<NewsItem>>(News + "?pageSize=1&search=ден&category=uchilishten-zhivot");
        Assert.Equal(2, first!.TotalCount);
        Assert.Equal(two.Id, Assert.Single(first.Items).Id);
        Assert.Equal(one.Id, Assert.Single((await admin.GetFromJsonAsync<NewsPage<NewsItem>>(News + "?pageSize=1&page=2"))!.Items).Id);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgSiteDbContext>();
            var instant = DateTime.UtcNow;
            await db.Articles.ExecuteUpdateAsync(set => set.SetProperty(a => a.PublishedAt, instant));
        }
        var sorted = await admin.GetFromJsonAsync<NewsPage<NewsItem>>(News);
        Assert.Equal(new[] { one.Id, two.Id }.OrderDescending(), sorted!.Items.Select(i => i.Id));
        Assert.Empty((await admin.GetFromJsonAsync<NewsPage<NewsItem>>(News + "?category=other"))!.Items);
        foreach (var query in new[] { "?page=0", "?pageSize=101", "?category=!" })
            Assert.Equal(BadRequest, (await admin.GetAsync(News + query)).StatusCode);
        Assert.Equal(OK, (await admin.PutAsJsonAsync($"{Desk}/categories/{input.CategoryId}", new CategoryInput("Hidden", false))).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<CategoryDto[]>(News + "/categories"))!);
        Assert.Equal(OK, (await admin.GetAsync($"{News}/{one.Slug}")).StatusCode);
        Assert.Equal(BadRequest, (await admin.PostAsJsonAsync(Desk, input)).StatusCode);
    }

    private static async Task<HttpResponseMessage> Upload(HttpClient client, byte[] data)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(data), "file", "../fake.jpg" } };
        return await client.PostAsync(Desk + "/images", form);
    }

    [PostgresFact]
    public Task CoversFollowPublicSnapshot() => CheckCovers(null);

    [PostgresFact]
    public async Task PrivateStoreFollowsPublicSnapshot()
    {
        using var fake = new TestS3();
        app = app.WithWebHostBuilder(b => b.ConfigureServices(services =>
            services.AddSingleton<IObjectStorage>(new S3ObjectStorage(fake, "private"))));
        await CheckCovers(fake);
    }

    private async Task CheckCovers(TestS3? fake)
    {
        using var admin = await SignedIn();
        using var visitor = Client();
        var input = await Input(admin);
        Assert.Equal(BadRequest, (await Upload(admin, "<svg/>"u8.ToArray())).StatusCode);
        Assert.Equal(RequestEntityTooLarge, (await Upload(admin, new byte[5242881])).StatusCode);
        using var bitmap = new SKBitmap(8, 8);
        foreach (var format in new[] { SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Webp })
        {
            using var valid = bitmap.Encode(format, 90);
            Assert.Equal(Created, (await Upload(admin, valid.ToArray())).StatusCode);
        }
        using var large = new SKBitmap(4097, 1);
        using var wide = large.Encode(SKEncodedImageFormat.Png, 90);
        Assert.Equal(BadRequest, (await Upload(admin, wide.ToArray())).StatusCode);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var image = await CreatedAs<ImageInfo>(await Upload(admin, png.ToArray()));
        var path = $"{News}/images/{image.Id}";
        Assert.Equal(NotFound, (await visitor.GetAsync(path)).StatusCode);
        if (fake != null)
        {
            Assert.Equal(0, fake.Reads);
            fake.Offline = true;
            var failed = await admin.GetAsync($"{Desk}/images/{image.Id}");
            Assert.Equal(ServiceUnavailable, failed.StatusCode);
            Assert.DoesNotContain("private error", await failed.Content.ReadAsStringAsync());
            Assert.Equal(OK, (await visitor.GetAsync(News)).StatusCode);
            fake.Offline = false;
        }
        Assert.Equal(OK, (await admin.GetAsync($"{Desk}/images/{image.Id}")).StatusCode);
        input = input with { CoverId = image.Id, Alt = "Корицата" };
        using var editor = await SignedIn((await Create(admin, "other@example.invalid", "Editor")).Email);
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync(Desk, input)).StatusCode);
        Assert.Equal(NotFound, (await editor.GetAsync($"{Desk}/images/{image.Id}")).StatusCode);
        var article = await CreatedAs<EditorialDetail>(await admin.PostAsJsonAsync(Desk, input));
        Assert.Equal(NotFound, (await visitor.GetAsync(path)).StatusCode);
        article = await Move(admin, await Move(admin, article, "submit"), "publish");
        Assert.Equal("image/webp", (await visitor.GetAsync(path)).Content.Headers.ContentType?.MediaType);
        article = await Move(admin, article, "draft");
        var replacement = await CreatedAs<ImageInfo>(await Upload(admin, png.ToArray()));
        var pendingPath = $"{News}/images/{replacement.Id}";
        var edit = new EditNews(article.Version, input with { CoverId = replacement.Id });
        Assert.Equal(NoContent, (await admin.PutAsJsonAsync($"{Desk}/{article.Id}", edit)).StatusCode);
        Assert.Equal(NotFound, (await visitor.GetAsync(pendingPath)).StatusCode);
        Assert.Equal(OK, (await visitor.GetAsync(path)).StatusCode);
        article = (await admin.GetFromJsonAsync<EditorialDetail>($"{Desk}/{article.Id}"))!;
        await Move(admin, article, "archive");
        Assert.Equal(NotFound, (await visitor.GetAsync(path)).StatusCode);
    }
}
