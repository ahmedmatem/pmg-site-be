using Pmg.Api.Controllers;
using Pmg.Application;
using Xunit;

namespace Pmg.UnitTests;

public class HealthControllerTests
{
    [Fact]
    public void LivenessDoesNotQueryDatabase()
    {
        var database = new Probe();
        Assert.Equal("healthy", new HealthController(database).Live().Status);
        Assert.Null(database.Received);
    }

    [Fact]
    public async Task ReadinessPassesRequestCancellationToDatabase()
    {
        using var source = new CancellationTokenSource();
        var database = new Probe();
        var response = await new HealthController(database).Ready(source.Token);
        Assert.Equal(source.Token, database.Received);
        Assert.Equal("ready", response.Value?.Status);
    }

    private sealed class Probe : IDatabaseReadiness
    {
        public CancellationToken? Received { get; private set; }

        public Task<bool> CanConnectAsync(CancellationToken cancellationToken)
        {
            Received = cancellationToken;
            return Task.FromResult(true);
        }
    }
}
