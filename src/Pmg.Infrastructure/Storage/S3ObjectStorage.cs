using Amazon.S3;
using Amazon.S3.Model;
using Pmg.Application;
using System.Net;

namespace Pmg.Infrastructure;

internal sealed class S3ObjectStorage(IAmazonS3 client, string bucket) : IObjectStorage
{
    public Task PutAsync(string key, Stream input, string contentType, CancellationToken ct) =>
        StorageFailure.Guard(async () =>
        {
            try
            {
                return await client.PutObjectAsync(new PutObjectRequest
                {
                    BucketName = bucket, Key = key, ContentType = contentType, InputStream = input,
                    AutoCloseStream = false, IfNoneMatch = "*", UseChunkEncoding = false,
                    DisablePayloadSigning = true, DisableDefaultChecksumValidation = true
                }, ct);
            }
            catch (AmazonS3Exception e) when (e.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
            {
                throw new StorageFailure(true);
            }
        }, ct);

    public Task<Stream?> OpenAsync(string key, CancellationToken ct) => StorageFailure.Guard<Stream?>(async () =>
    {
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest { BucketName = bucket, Key = key }, ct);
            // Complete the private cover download before sending HTTP headers so failures can still return 503.
            var result = new MemoryStream();
            if (key.StartsWith("documents/", StringComparison.Ordinal))
            {
                var chunk = new byte[65536];
                int read;
                while ((read = await response.ResponseStream.ReadAsync(chunk, ct)) > 0)
                {
                    if (result.Length + read > DocumentFormats.Limit) throw new StorageFailure();
                    result.Write(chunk, 0, read);
                }
            }
            else await response.ResponseStream.CopyToAsync(result, ct);
            result.Position = 0;
            return result;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound && e.ErrorCode != "NoSuchBucket")
        { return null; }
    }, ct);

    public Task<bool> ExistsAsync(string key, CancellationToken ct) => StorageFailure.Guard(async () =>
    {
        try
        {
            await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = bucket, Key = key }, ct);
            return true;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound && e.ErrorCode != "NoSuchBucket")
        { return false; }
    }, ct);

    public Task DeleteAsync(string key, CancellationToken ct) => StorageFailure.Guard(() =>
        client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = key }, ct), ct);
}
