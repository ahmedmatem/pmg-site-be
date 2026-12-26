using Microsoft.Extensions.DependencyInjection;
using Pmg.Application;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Pmg.Api.Controllers;
using Xunit;

namespace Pmg.IntegrationTests;

public class ApiTests
{
    private const string Health = "/api/v1/health";

    [Fact]
    public async Task UnexpectedFailuresAreRedacted()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddScoped<IDatabaseReadiness>(_ => throw new InvalidOperationException("private-marker"))));
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Health + "/ready");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("private-marker", await response.Content.ReadAsStringAsync());
    }
    [Theory]
    [InlineData("http://localhost:4200", true)]
    [InlineData("https://other.invalid", false)]
    public async Task OnlyConfiguredOriginCanSendCredentialedRequests(string origin, bool allowed)
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, Health);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "PATCH");
        using var response = await client.SendAsync(request);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Credentials"));
        if (allowed)
        {
            Assert.Equal(origin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
            Assert.Contains("PATCH", response.Headers.GetValues("Access-Control-Allow-Methods").Single());
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host=localhost;Port=redaction-marker")]
    public void ProductionRejectsInvalidConfigurationWithoutEchoingInput(string value)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseEnvironment("Production").UseSetting("ConnectionStrings:DefaultConnection", value));
        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("DefaultConnection", error.Message);
        Assert.DoesNotContain("redaction-marker", error.ToString());
    }


    [Fact]
    public async Task DatabaseOutageOnlyAffectsReadiness()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection",
                "Host=127.0.0.1;Port=1;Database=offline;Username=probe;Password=redaction-marker;Timeout=1"));
        using var client = factory.CreateClient();
        Assert.Equal("healthy", (await client.GetFromJsonAsync<HealthResponse>(Health))?.Status);
        using var response = await client.GetAsync(Health + "/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(503, problem?.Status);
        Assert.Null(problem?.Detail);
        Assert.DoesNotContain("redaction-marker", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    public async Task OpenApiIsDevelopmentOnly(string environment, HttpStatusCode expected)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseEnvironment(environment).UseSetting("Storage:Provider", "Local").UseSetting("ConnectionStrings:DefaultConnection",
                "Host=localhost;Database=test;Username=test"));
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(expected, response.StatusCode);
        if (response.IsSuccessStatusCode)
        {
            Assert.Contains(Health + "/ready", await response.Content.ReadAsStringAsync());
        }
    }

    [PostgresFact]
    public async Task ConfiguredPostgresIsReady()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var result = await client.GetFromJsonAsync<HealthResponse>(Health + "/ready");
        Assert.Equal("ready", result?.Status);
    }
}

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_POSTGRES_TESTS") != "1")
        {
            Skip = "Set RUN_POSTGRES_TESTS=1 with a running test database.";
        }
    }
}
