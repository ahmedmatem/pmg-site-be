using SkiaSharp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Pmg.Application;

namespace Pmg.Infrastructure;

internal sealed class LocalNewsImages : INewsImages
{
    private readonly string root;

    public LocalNewsImages(IConfiguration config, IWebHostEnvironment host)
    {
        root = Path.GetFullPath(config["News:ImageDirectory"] ?? "App_Data/news", host.ContentRootPath);
        var web = Path.GetFullPath(host.WebRootPath ?? Path.Combine(host.ContentRootPath, "wwwroot"));
        var relative = Path.GetRelativePath(web, root);
        if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar))
            throw new InvalidOperationException("News:ImageDirectory must be outside the web root.");
    }

    private string FileName(Guid id) => Path.Combine(root, $"{id:N}.webp");
    public void Remove(Guid id) => File.Delete(FileName(id));

    public Stream Open(Guid id)
    {
        try { return File.OpenRead(FileName(id)); }
        catch (IOException) { throw new NewsError(404, "Cover unavailable."); }
    }

    public async Task<ImageInfo> SaveAsync(Stream input, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, ct);
        using var data = SKData.CreateCopy(buffer.ToArray());
        using var codec = SKCodec.Create(data);
        var invalid = new NewsError(400, "Expected JPEG, PNG or WebP up to 4096 x 4096 and 12 MP.");
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png
            or SKEncodedImageFormat.Webp)) throw invalid;
        var info = codec.Info;
        if (info.Width > 4096 || info.Height > 4096 || (long)info.Width * info.Height > 12_000_000)
            throw invalid;

        using var bitmap = new SKBitmap(info.Width, info.Height);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) throw invalid;
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Webp, 85) ?? throw invalid;
        var id = Guid.NewGuid();
        Directory.CreateDirectory(root);
        try
        {
            await using var output = new FileStream(FileName(id), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await output.WriteAsync(encoded.ToArray(), ct);
            return new(id, info.Width, info.Height, encoded.Size);
        }
        catch
        {
            Remove(id);
            throw;
        }
    }
}
