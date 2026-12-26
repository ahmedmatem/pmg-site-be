using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Pmg.Application;
using Pmg.Infrastructure;
using Xunit;

namespace Pmg.IntegrationTests;

public sealed class StorageConfigurationTests
{
    [Theory]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("Local")]
    [InlineData("S3")]
    public void InvalidProductionSettingsFailClosed(string provider)
    {
        using var host = new WebApplicationFactory<Program>();
        using var app = host.WithWebHostBuilder(b => b.UseEnvironment("Production")
            .UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Username=test;Database=test")
            .UseSetting("Storage:Provider", provider)
            .UseSetting("Storage:LocalDirectory", "wwwroot/data")
            .UseSetting("Storage:S3:Endpoint", "http://example.invalid")
            .UseSetting("Storage:S3:Bucket", "private")
            .UseSetting("Storage:S3:Region", "auto")
            .UseSetting("Storage:S3:SecretAccessKey", "redaction-marker"));
        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
        Assert.Contains("Storage", error.Message);
        Assert.DoesNotContain("redaction-marker", error.ToString());
    }

    [Fact]
    public void S3RegistrationNeedsNoNetwork()
    {
        using var host = new WebApplicationFactory<Program>();
        using var app = host.WithWebHostBuilder(b => b
            .UseSetting("Storage:Provider", "S3")
            .UseSetting("Storage:S3:Endpoint", "https://example.invalid")
            .UseSetting("Storage:S3:Bucket", "private")
            .UseSetting("Storage:S3:Region", "auto")
            .UseSetting("Storage:S3:AccessKeyId", Guid.NewGuid().ToString())
            .UseSetting("Storage:S3:SecretAccessKey", Guid.NewGuid().ToString()));
        Assert.IsType<S3ObjectStorage>(app.Services.GetRequiredService<IObjectStorage>());
    }
}
