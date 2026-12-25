using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pmg.Application;
using Pmg.Infrastructure;
using Xunit;
using static System.Net.HttpStatusCode;

namespace Pmg.IntegrationTests;

public sealed class IdentityTests : IAsyncLifetime
{
    private const string Auth = "/api/v1/auth/";
    private const string Users = "/api/v1/admin/users";
    private const string Root = "root@example.invalid";
    private readonly string password = $"Aa1!{Guid.NewGuid():N}";
    private readonly string database = $"pmg_test_{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> host = new();
    private WebApplicationFactory<Program> app = null!;
    private NpgsqlConnection? server;

    public async Task InitializeAsync()
    {
        var config = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection"));
        Assert.Contains(config.Host, new[] { "localhost", "127.0.0.1", "::1" });
        config.Pooling = false;
        server = new NpgsqlConnection(config.ConnectionString);
        await server.OpenAsync();
        await new NpgsqlCommand($"CREATE DATABASE {database}", server).ExecuteNonQueryAsync();
        config.Database = database;
        app = host.WithWebHostBuilder(b => b.UseEnvironment("Production")
            .UseSetting("ConnectionStrings:DefaultConnection", config.ConnectionString));
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgSiteDbContext>();
        Assert.Equal(database, db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        await Bootstrap(Root, password);
    }

    private async Task Bootstrap(string email, string secret)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAccounts>().BootstrapAsync(email, secret, default);
    }

    public async Task DisposeAsync()
    {
        await host.DisposeAsync();
        if (server is not null)
        {
            await new NpgsqlCommand($"DROP DATABASE IF EXISTS {database}", server).ExecuteNonQueryAsync();
            await server.DisposeAsync();
        }
    }

    private HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
    });

    private static async Task Csrf(HttpClient client)
    {
        var response = await client.GetAsync(Auth + "csrf");
        Assert.Equal(NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie");
        foreach (var cookie in cookies.Where(c => c.StartsWith("Pmg.Antiforgery=")))
            Assert.Contains("httponly", cookie.ToLowerInvariant());
        var token = cookies.Single(c => c.StartsWith("XSRF-TOKEN="));
        Assert.DoesNotContain("httponly", token.ToLowerInvariant());
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", token.Split(';')[0].Split('=')[1]);
    }

    private async Task<HttpClient> SignedIn(string email = Root)
    {
        var client = Client();
        await Csrf(client);
        var response = await client.PostAsJsonAsync(Auth + "login", new { email, password });
        Assert.Equal(NoContent, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("Pmg.Session=")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);
        await Csrf(client);
        return client;
    }

    private async Task<UserDetails> Create(HttpClient client, string email, string role)
    {
        var result = await client.PostAsJsonAsync(Users, new CreateUser(email, "Test Name", password, [role]));
        Assert.Equal(Created, result.StatusCode);
        var json = await result.Content.ReadAsStringAsync();
        Assert.DoesNotContain(password, json);
        Assert.DoesNotContain("password", json.ToLowerInvariant());
        Assert.DoesNotContain("stamp", json.ToLowerInvariant());
        return (await result.Content.ReadFromJsonAsync<UserDetails>())!;
    }

    [PostgresFact]
    public async Task BootstrapAndSession()
    {
        await Bootstrap(Root, password + "x");
        await Assert.ThrowsAsync<AccountError>(() => Bootstrap("other@example.invalid", password));
        using var client = Client();
        Assert.Equal(Unauthorized, (await client.GetAsync(Users)).StatusCode);
        var body = new { email = Root, password };
        Assert.Equal(BadRequest, (await client.PostAsJsonAsync(Auth + "login", body)).StatusCode);
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", "invalid");
        Assert.Equal(BadRequest, (await client.PostAsJsonAsync(Auth + "login", body)).StatusCode);
        await Csrf(client);
        Assert.Equal(NoContent, (await client.PostAsJsonAsync(Auth + "login", body)).StatusCode);
        Assert.Equal(BadRequest, (await client.PostAsync(Auth + "logout", null)).StatusCode);
        var valid = new CreateUser("csrf@example.invalid", "Test", password, ["Editor"]);
        Assert.Equal(BadRequest, (await client.PostAsJsonAsync(Users, valid)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(BadRequest, (await client.PostAsync(Auth + "logout", null)).StatusCode);
        Assert.Equal(BadRequest, (await client.PostAsJsonAsync(Users, valid)).StatusCode);
        await Csrf(client);
        var me = await client.GetFromJsonAsync<CurrentUser>(Auth + "me");
        Assert.Equal("Admin", Assert.Single(me!.Roles));
        Assert.Equal(NoContent, (await client.PostAsync(Auth + "logout", null)).StatusCode);
        Assert.Equal(Unauthorized, (await client.GetAsync(Auth + "me")).StatusCode);
    }

    [PostgresFact]
    public async Task UserManagementAndRevocation()
    {
        using var admin = await SignedIn();
        var me = await admin.GetFromJsonAsync<CurrentUser>(Auth + "me");
        Assert.Equal(Conflict, (await admin.PatchAsJsonAsync($"{Users}/{me!.Id}", new { isActive = false })).StatusCode);
        var editor = new { roles = new[] { "Editor" } };
        Assert.Equal(Conflict, (await admin.PutAsJsonAsync($"{Users}/{me.Id}/roles", editor)).StatusCode);
        var user = await Create(admin, "writer@example.invalid", "Editor");
        var url = $"{Users}/{user.Id}";
        Assert.Equal(OK, (await admin.GetAsync(url)).StatusCode);
        Assert.Equal(NotFound, (await admin.GetAsync(Users + "/missing")).StatusCode);
        Assert.Equal(Conflict, (await admin.PostAsJsonAsync(Users,
            new CreateUser(user.Email.ToUpperInvariant(), "Copy", password, ["Editor"]))).StatusCode);
        Assert.Equal(BadRequest, (await admin.PutAsJsonAsync(url + "/roles", new { roles = new[] { "Teacher" } })).StatusCode);
        var page = await admin.GetFromJsonAsync<UserPage>(Users + "?search=WRITER&pageSize=1");
        Assert.Equal(user.Id, Assert.Single(page!.Items).Id);
        using var writer = await SignedIn(user.Email);
        Assert.Equal(Forbidden, (await writer.GetAsync(Users)).StatusCode);
        Assert.Equal(NoContent, (await admin.PutAsJsonAsync(url + "/roles", new { roles = new[] { "Publisher" } })).StatusCode);
        Assert.Equal(Unauthorized, (await writer.GetAsync(Auth + "me")).StatusCode);
        using var publisher = await SignedIn(user.Email);
        Assert.Equal(Forbidden, (await publisher.GetAsync(Users)).StatusCode);
        Assert.Equal(NoContent, (await admin.PatchAsJsonAsync(url, new { displayName = "Changed", isActive = false })).StatusCode);
        Assert.Equal(Unauthorized, (await publisher.GetAsync(Auth + "me")).StatusCode);
        await Csrf(publisher);
        Assert.Equal(Unauthorized, (await publisher.PostAsJsonAsync(Auth + "login", new { user.Email, password })).StatusCode);
    }

    [PostgresFact]
    public async Task ResetAndLockout()
    {
        using var admin = await SignedIn();
        var user = await Create(admin, "reset@example.invalid", "Editor");
        using var client = await SignedIn(user.Email);
        var login = new { user.Email, password = password + "x" };
        Assert.Equal(NoContent, (await admin.PostAsJsonAsync($"{Users}/{user.Id}/password", login)).StatusCode);
        Assert.Equal(Unauthorized, (await client.GetAsync(Auth + "me")).StatusCode);
        await Csrf(client);
        Assert.Equal(NoContent, (await client.PostAsJsonAsync(Auth + "login", login)).StatusCode);
        using var another = Client();
        await Csrf(another);
        for (var i = 0; i < 5; i++)
            Assert.Equal(Unauthorized, (await another.PostAsJsonAsync(Auth + "login", new { user.Email, password })).StatusCode);
        Assert.Equal(Unauthorized, (await another.PostAsJsonAsync(Auth + "login", login)).StatusCode);
    }

    [PostgresFact]
    public async Task ConcurrentSelfDemotionsPreserveOneAdmin()
    {
        using var first = await SignedIn();
        var me = await first.GetFromJsonAsync<CurrentUser>(Auth + "me");
        var other = await Create(first, "second@example.invalid", "Admin");
        using var second = await SignedIn(other.Email);
        var replacement = new { roles = new[] { "Editor" } };
        var results = await Task.WhenAll(first.PutAsJsonAsync($"{Users}/{me!.Id}/roles", replacement),
            second.PutAsJsonAsync($"{Users}/{other.Id}/roles", replacement));
        Assert.Single(results, r => r.StatusCode == Conflict);
        Assert.Single(results, r => r.StatusCode == NoContent);
    }

    [PostgresFact]
    public async Task LoginRateLimitReturnsProblemDetails()
    {
        using var client = Client();
        await Csrf(client);
        var input = new { email = "absent@example.invalid", password };
        for (var i = 0; i < 20; i++)
            Assert.Equal(Unauthorized, (await client.PostAsJsonAsync(Auth + "login", input)).StatusCode);
        var response = await client.PostAsJsonAsync(Auth + "login", input);
        Assert.Equal(TooManyRequests, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
