namespace Pmg.Application;

/// <summary>Caller owns both input and returned streams. Writes are create-only.</summary>
public interface IObjectStorage
{
    Task PutAsync(string key, Stream input, string contentType, CancellationToken ct);
    Task<Stream?> OpenAsync(string key, CancellationToken ct);
    Task<bool> ExistsAsync(string key, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
}
