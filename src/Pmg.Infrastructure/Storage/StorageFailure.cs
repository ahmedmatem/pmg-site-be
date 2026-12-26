namespace Pmg.Infrastructure;

internal sealed class StorageFailure(bool conflict = false) : Exception("Object storage unavailable.")
{
    public bool Conflict { get; } = conflict;

    internal static async Task<T> Guard<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try { return await operation(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (StorageFailure) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Amazon.Runtime.AmazonClientException
            or Amazon.Runtime.AmazonServiceException or HttpRequestException or OperationCanceledException or TimeoutException)
        {
            throw new StorageFailure();
        }
    }
}
