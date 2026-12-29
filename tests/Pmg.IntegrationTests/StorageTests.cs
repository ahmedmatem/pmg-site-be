using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Pmg.Application;
using Pmg.Infrastructure;
using System.Net;
using Xunit;

namespace Pmg.IntegrationTests;

internal sealed class TestS3() : AmazonS3Client(new AnonymousAWSCredentials(), RegionEndpoint.USEast1)
{
    internal Dictionary<string, byte[]> Files { get; } = new();
    internal bool Offline { get; set; }
    internal int Reads { get; private set; }

    private byte[] Find(string key)
    {
        if (Offline) throw new AmazonS3Exception("private error") { StatusCode = HttpStatusCode.ServiceUnavailable };
        return Files.TryGetValue(key, out var value) ? value :
            throw new AmazonS3Exception("missing") { StatusCode = HttpStatusCode.NotFound };
    }

    public override Task<GetObjectMetadataResponse> GetObjectMetadataAsync(GetObjectMetadataRequest request, CancellationToken ct)
    {
        Find(request.Key);
        return Task.FromResult(new GetObjectMetadataResponse());
    }

    public override Task<GetObjectResponse> GetObjectAsync(GetObjectRequest request, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult(new GetObjectResponse { ResponseStream = new MemoryStream(Find(request.Key)) });
    }

    public override async Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request, CancellationToken ct)
    {
        Assert.Equal("private", request.BucketName);
        Assert.Equal(request.Key.StartsWith("documents/", StringComparison.Ordinal) ? "application/pdf" : "image/webp", request.ContentType);
        Assert.Equal("*", request.IfNoneMatch);
        Assert.True(request.DisablePayloadSigning);
        Assert.True(request.DisableDefaultChecksumValidation);
        using var buffer = new MemoryStream();
        await request.InputStream.CopyToAsync(buffer, ct);
        if (!Files.TryAdd(request.Key, buffer.ToArray()))
            throw new AmazonS3Exception("exists") { StatusCode = HttpStatusCode.PreconditionFailed };
        return new();
    }

    public override Task<DeleteObjectResponse> DeleteObjectAsync(DeleteObjectRequest request, CancellationToken ct)
    {
        Files.Remove(request.Key);
        return Task.FromResult(new DeleteObjectResponse());
    }
}

public sealed class StorageTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory().FullName;
    private readonly string key = INewsImages.Key(Guid.NewGuid());
    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public async Task LocalAndLegacy()
    {
        var local = new LocalObjectStorage(Path.Combine(root, "store"), root);
        foreach (var bad in new[] { "../escape.png", "/x/a.png", "news/../a.webp", @"news\x.webp" })
            await Assert.ThrowsAsync<ArgumentException>(() => local.OpenAsync(bad, default));
        using var data = new MemoryStream([1, 2]);
        await local.PutAsync(key, data, "image/webp", default);
        Assert.True(data.CanRead);
        await using (var read = await local.OpenAsync(key, default)) Assert.Equal(1, read!.ReadByte());
        await local.DeleteAsync(key, default);
        Assert.False(await local.ExistsAsync(key, default));
        await File.WriteAllBytesAsync(Path.Combine(root, Path.GetFileName(key)), [3]);
        await using var old = await local.OpenAsync(key, default);
        Assert.Equal(3, old!.ReadByte());
    }

    [Fact]
    public async Task SafeTransfer()
    {
        using var client = new TestS3();
        var target = new S3ObjectStorage(client, "private");
        var source = new LocalObjectStorage(root, root);
        Task<string> Copy(bool dry = false) => CoverTransfer.CopyAsync(source, target, key, dry, default);
        Assert.Equal("missing", await Copy());
        await File.WriteAllBytesAsync(Path.Combine(root, Path.GetFileName(key)), [7, 8]);
        Assert.Equal("would copy", await Copy(true));
        Assert.Empty(client.Files);
        Assert.Equal("copied", await Copy());
        Assert.Equal("verified", await Copy());
        client.Files[key][0] = 9;
        Assert.Equal("conflict", await Copy());
        Assert.Equal(9, client.Files[key][0]);
        await target.DeleteAsync(key, default);
        Assert.Null(await target.OpenAsync(key, default));
        client.Offline = true;
        await Assert.ThrowsAsync<StorageFailure>(() => target.OpenAsync(key, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => target.OpenAsync(key, new(true)));
    }
}
