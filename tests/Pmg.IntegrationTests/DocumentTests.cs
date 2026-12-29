using System.Data.Common;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pmg.Application;
using Pmg.Domain;
using Pmg.Infrastructure;
using Xunit;
using static System.Net.HttpStatusCode;

namespace Pmg.IntegrationTests;

public sealed class DocumentTests : PostgresApi
{
    private const string Desk = "/api/v1/admin/documents";
    private const string Public = "/api/v1/documents";
    private static readonly byte[] First = "%PDF-1.7\nfirst\n%%EOF"u8.ToArray();
    private static readonly byte[] Second = "%PDF-1.7\nsecond\n%%EOF"u8.ToArray();

    private static async Task<HttpResponseMessage> Upload(HttpClient client, byte[] bytes)
    {
        using var form = new MultipartFormDataContent();
        var body = new ByteArrayContent(bytes);
        body.Headers.ContentType = new("application/pdf");
        form.Add(body, "file", "test.pdf");
        return await client.PostAsync(Desk + "/files", form);
    }

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.Equal(Created, response.StatusCode);
        Assert.DoesNotContain("storageKey", await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<DocumentEditorialDetail> Move(HttpClient client, DocumentEditorialDetail doc, params string[] actions)
    {
        var url = $"{Desk}/{doc.Id}";
        foreach (var action in actions)
        {
            if (action != "reload")
                Assert.Equal(NoContent, (await client.PostAsJsonAsync(url + "/" + action, new { doc.Version, comment = "check" })).StatusCode);
            doc = (await client.GetFromJsonAsync<DocumentEditorialDetail>(url))!;
        }
        return doc;
    }

    [PostgresFact]
    public async Task UploadLimitsAndAuthorization()
    {
        using var guest = Client();
        using var admin = await SignedIn();
        Assert.Equal(Unauthorized, (await Upload(guest, First)).StatusCode);
        Assert.Equal(BadRequest, (await Upload(admin, "wrong file"u8.ToArray())).StatusCode);
        Assert.Equal(RequestEntityTooLarge, (await Upload(admin, new byte[DocumentFormats.Limit + 1])).StatusCode);
        Assert.Equal(RequestEntityTooLarge, (await Upload(admin, new byte[DocumentFormats.Limit + 65537])).StatusCode);
        Assert.Equal(BadRequest, (await guest.GetAsync(Public + "?search=" + new string('x', 121))).StatusCode);
        admin.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(BadRequest, (await Upload(admin, First)).StatusCode);
    }

    [PostgresFact]
    public async Task LocalSnapshotsAndOwnership()
    {
        using var guest = Client();
        using var admin = await SignedIn();
        using var editor = await SignedIn((await Create(admin, "ed@example.invalid", "Editor")).Email);
        using var reviewer = await SignedIn((await Create(admin, "review@example.invalid", "Publisher")).Email);
        var category = await Read<CategoryDto>(await admin.PostAsJsonAsync(Desk + "/categories", new CategoryInput("Формуляри")));
        var file = await Read<UploadedDocument>(await Upload(editor, First));
        var input = new DocumentInput("Test", "Summary", category.Id, file.Id);
        Assert.Equal(Forbidden, (await admin.PostAsJsonAsync(Desk, input)).StatusCode);
        Assert.Equal(Forbidden, (await editor.GetAsync(Desk + "/categories")).StatusCode);
        var doc = await Read<DocumentEditorialDetail>(await editor.PostAsJsonAsync(Desk, input));
        var download = $"{Public}/{doc.Id}/download";
        var url = $"{Desk}/{doc.Id}";
        Assert.Equal(NotFound, (await guest.GetAsync(download)).StatusCode);
        Assert.Equal(NotFound, (await editor.GetAsync($"{Desk}/{file.Id}/download")).StatusCode);
        Assert.Equal(First, await reviewer.GetByteArrayAsync(url + "/download"));
        Assert.Equal(Forbidden, (await reviewer.PutAsJsonAsync(url, new EditDocument(doc.Version, input))).StatusCode);
        doc = await Move(editor, doc, "submit");
        Assert.Equal(Forbidden, (await editor.PostAsJsonAsync(url + "/publish", new { doc.Version })).StatusCode);
        doc = await Move(reviewer, doc, "return");
        Assert.Equal("check", doc.ReturnComment);
        doc = await Move(reviewer, await Move(editor, doc, "submit"), "publish");
        var response = await guest.GetAsync(download);
        Assert.Equal(First, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("test.pdf", response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        var filter = $"{Public}?search=TEST&category={category.Slug}&pageSize=1";
        Assert.Single((await guest.GetFromJsonAsync<DocumentPage<DocumentItem>>(filter))!.Items);
        Assert.Empty((await guest.GetFromJsonAsync<DocumentPage<DocumentItem>>(filter + "&page=2"))!.Items);
        doc = await Move(editor, doc, "draft");
        var replacement = await Read<UploadedDocument>(await Upload(editor, Second));
        var edit = new EditDocument(doc.Version, input with { UploadedFileId = replacement.Id, Title = "Revised" });
        var results = await Task.WhenAll(editor.PutAsJsonAsync(url, edit), editor.PutAsJsonAsync(url, edit));
        Assert.Single(results, r => r.StatusCode == NoContent);
        Assert.Single(results, r => r.StatusCode == Conflict);
        Assert.Equal(Second, await reviewer.GetByteArrayAsync(url + "/download"));
        Assert.Equal(First, await guest.GetByteArrayAsync(download));
        Assert.DoesNotContain("Revised", await guest.GetStringAsync($"{Public}/{doc.Id}"));
        doc = await Move(editor, doc, "reload", "submit");
        var categoryUrl = $"{Desk}/categories/{category.Id}";
        Assert.Equal(OK, (await admin.PutAsJsonAsync(categoryUrl, new CategoryInput("New", false))).StatusCode);
        Assert.Equal(BadRequest, (await reviewer.PostAsJsonAsync(url + "/publish", new { doc.Version })).StatusCode);
        Assert.Equal(First, await guest.GetByteArrayAsync(download));
        Assert.Equal(OK, (await admin.PutAsJsonAsync(categoryUrl, new CategoryInput("New"))).StatusCode);
        doc = await Move(reviewer, doc, "publish");
        Assert.Equal(Second, await guest.GetByteArrayAsync(download));
        await Move(reviewer, doc, "archive");
        Assert.Equal(NotFound, (await guest.GetAsync(download)).StatusCode);
        Assert.Equal(NotFound, (await guest.GetAsync($"{Public}/{doc.Id}")).StatusCode);
    }

    [PostgresFact]
    public async Task MissingAndUnavailablePrivateFiles()
    {
        using var fake = new TestS3();
        app = app.WithWebHostBuilder(b => b.ConfigureServices(services =>
            services.AddSingleton<IObjectStorage>(new S3ObjectStorage(fake, "private"))));
        using var admin = await SignedIn();
        using var editor = await SignedIn((await Create(admin, "other@example.invalid", "Editor")).Email);
        using var guest = Client();
        var category = await Read<CategoryDto>(await admin.PostAsJsonAsync(Desk + "/categories", new CategoryInput("Test")));
        var file = await Read<UploadedDocument>(await Upload(admin, First));
        var doc = await Read<DocumentEditorialDetail>(await admin.PostAsJsonAsync(Desk, new DocumentInput("A", "B", category.Id, file.Id)));
        var url = $"{Public}/{doc.Id}/download";
        Assert.Equal(NotFound, (await editor.GetAsync($"{Desk}/{doc.Id}/download")).StatusCode);
        Assert.Equal(NotFound, (await guest.GetAsync(url)).StatusCode);
        Assert.Equal(0, fake.Reads);
        await Move(admin, doc, "submit", "publish");
        Assert.Equal(First, await guest.GetByteArrayAsync(url));
        fake.Offline = true;
        var error = await guest.GetAsync(url);
        Assert.Equal(ServiceUnavailable, error.StatusCode);
        Assert.Equal("application/problem+json", error.Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain("private", await error.Content.ReadAsStringAsync());
        fake.Offline = false;
        fake.Files.Values.Single()[0] = 0;
        Assert.Equal(ServiceUnavailable, (await guest.GetAsync(url)).StatusCode);
        fake.Files.Clear();
        Assert.Equal(ServiceUnavailable, (await guest.GetAsync(url)).StatusCode);
    }

    private sealed class LostConfirmation : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default) => throw new IOException("Confirmation lost");
    }

    [PostgresFact]
    public async Task CompensateOnlyBeforeCommit()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgSiteDbContext>();
        using var fake = new TestS3();
        var storage = new S3ObjectStorage(fake, "private");
        async Task Fail(PmgSiteDbContext context, string owner)
        {
            var service = new DocumentTransfers(new(), new DocumentRepository(context),
                new DocumentFiles(context, storage, NullLogger<DocumentFiles>.Instance));
            using var input = new MemoryStream(First);
            var error = await Assert.ThrowsAsync<DocumentError>(() =>
                service.UploadAsync(new(owner, true, true), input, "test.pdf", "application/pdf", default));
            Assert.Equal(503, error.Status);
        }
        await Fail(db, "missing-owner");
        Assert.Empty(fake.Files);
        var options = new DbContextOptionsBuilder<PmgSiteDbContext>(scope.ServiceProvider
            .GetRequiredService<DbContextOptions<PmgSiteDbContext>>()).AddInterceptors(new LostConfirmation()).Options;
        await using var uncertain = new PmgSiteDbContext(options);
        await Fail(uncertain, (await db.Users.SingleAsync()).Id);
        var saved = await db.DocumentFiles.AsNoTracking().SingleAsync();
        Assert.Equal(First, fake.Files[saved.StorageKey]);
    }
}
