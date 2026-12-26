using System.Net.Http.Json;
using Pmg.Application;
using Xunit;
using static System.Net.HttpStatusCode;

namespace Pmg.IntegrationTests;

public sealed class IdentityTests : PostgresApi
{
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
