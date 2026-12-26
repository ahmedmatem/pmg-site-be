using SkiaSharp;
using Pmg.Application;

namespace Pmg.Infrastructure;

internal sealed class NewsImages(IObjectStorage storage) : INewsImages
{
    private static NewsError Unavailable() => new(503, "Image storage unavailable.");

    public async Task RemoveAsync(Guid id, CancellationToken ct)
    {
        try { await storage.DeleteAsync(INewsImages.Key(id), ct); }
        catch (StorageFailure) { throw Unavailable(); }
    }

    public async Task<Stream> OpenAsync(string key, CancellationToken ct)
    {
        try { return await storage.OpenAsync(key, ct) ?? throw new NewsError(404, "Cover unavailable."); }
        catch (StorageFailure) { throw Unavailable(); }
    }

    public async Task<ImageInfo> SaveAsync(Stream input, CancellationToken ct)
    {
        var (image, bytes) = await EncodeAsync(input, ct);
        using var content = new MemoryStream(bytes);
        try { await storage.PutAsync(INewsImages.Key(image.Id), content, "image/webp", ct); }
        catch (StorageFailure) { throw Unavailable(); }
        return image;
    }

    private static async Task<(ImageInfo, byte[])> EncodeAsync(Stream input, CancellationToken ct)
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
        return (new(Guid.NewGuid(), info.Width, info.Height, encoded.Size), encoded.ToArray());
    }
}
