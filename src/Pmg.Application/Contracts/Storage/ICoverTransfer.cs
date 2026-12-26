namespace Pmg.Application;

public interface ICoverTransfer
{
    Task<int> RunAsync(bool dryRun, TextWriter report, CancellationToken ct);
}
