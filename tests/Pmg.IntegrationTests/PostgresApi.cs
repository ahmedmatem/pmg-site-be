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

public abstract class PostgresApi : IAsyncLifetime
{
    protected const string Auth = "/api/v1/auth/";
    protected const string Users = "/api/v1/admin/users";
    protected const string Root = "root@example.invalid";
    protected readonly string password = $"Aa1!{Guid.NewGuid():N}";
    private readonly string database = $"pmg_test_{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> host = new();
    protected WebApplicationFactory<Program> app = null!;
    private NpgsqlConnection? server;

    private readonly string images = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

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
            .UseSetting("Storage:Provider", "Local").UseSetting("Storage:LocalDirectory", images)
            .UseSetting("News:ImageDirectory", images)
            .UseSetting("ConnectionStrings:DefaultConnection", config.ConnectionString));
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgSiteDbContext>();
        Assert.Equal(database, db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        await Bootstrap(Root, password);
    }

    protected async Task Bootstrap(string email, string secret)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAccounts>().BootstrapAsync(email, secret, default);
    }

    public async Task DisposeAsync()
    {
        await host.DisposeAsync();
        if (Directory.Exists(images)) Directory.Delete(images, recursive: true);
        if (server is not null)
        {
            await new NpgsqlCommand($"DROP DATABASE IF EXISTS {database}", server).ExecuteNonQueryAsync();
            await server.DisposeAsync();
        }
    }

    protected HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
    });

    protected static async Task Csrf(HttpClient client)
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

    protected async Task<HttpClient> SignedIn(string email = Root)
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

    protected async Task<UserDetails> Create(HttpClient client, string email, string role)
    {
        var result = await client.PostAsJsonAsync(Users, new CreateUser(email, "Test Name", password, [role]));
        Assert.Equal(Created, result.StatusCode);
        var json = await result.Content.ReadAsStringAsync();
        Assert.DoesNotContain(password, json);
        Assert.DoesNotContain("password", json.ToLowerInvariant());
        Assert.DoesNotContain("stamp", json.ToLowerInvariant());
        return (await result.Content.ReadFromJsonAsync<UserDetails>())!;
    }
}
