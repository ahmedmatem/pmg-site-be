using Pmg.Application;
using System.Text.RegularExpressions;

namespace Pmg.Infrastructure;

internal sealed class LocalObjectStorage(string root, string legacy) : IObjectStorage
{
    private static string Resolve(string directory, string key)
    {
        if (!Regex.IsMatch(key, @"\A[a-z0-9_-]+/[a-z0-9_-]+\.[a-z0-9]+\z"))
            throw new ArgumentException("Invalid object key.");
        var file = Path.Combine(directory, key);
        if (new DirectoryInfo(Path.GetDirectoryName(file)!).LinkTarget != null || new FileInfo(file).LinkTarget != null)
            throw new StorageFailure();
        return file;
    }

    public Task PutAsync(string key, Stream input, string contentType, CancellationToken ct) =>
        StorageFailure.Guard(async () =>
        {
            var path = Resolve(root, key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await input.CopyToAsync(output, ct);
                File.Move(temp, path);
                return true;
            }
            catch (IOException) when (File.Exists(path)) { throw new StorageFailure(true); }
            finally { File.Delete(temp); }
        }, ct);

    private static Stream? Read(string path)
    {
        try { return File.OpenRead(path); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    public Task<Stream?> OpenAsync(string key, CancellationToken ct) => StorageFailure.Guard(() =>
    {
        var stream = Read(Resolve(root, key));
        if (stream == null && key.StartsWith("news/", StringComparison.Ordinal))
        {
            var old = Path.Combine(legacy, Path.GetFileName(key));
            if (new FileInfo(old).LinkTarget != null) throw new StorageFailure();
            stream = Read(old);
        }
        return Task.FromResult(stream);
    }, ct);

    public async Task<bool> ExistsAsync(string key, CancellationToken ct)
    {
        await using var stream = await OpenAsync(key, ct);
        return stream != null;
    }

    public Task DeleteAsync(string key, CancellationToken ct) => StorageFailure.Guard(() =>
    {
        try { File.Delete(Resolve(root, key)); }
        catch (DirectoryNotFoundException) { }
        return Task.FromResult(true);
    }, ct);
}
