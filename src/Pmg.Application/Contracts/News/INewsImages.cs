
namespace Pmg.Application;

public interface INewsImages
{
    Task<ImageInfo> SaveAsync(Stream input, CancellationToken ct);
    static string Key(Guid id) => $"news/{id:N}.webp";
    Task<Stream> OpenAsync(string key, CancellationToken ct);
    Task RemoveAsync(Guid id, CancellationToken ct);
}
