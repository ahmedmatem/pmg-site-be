using Microsoft.EntityFrameworkCore;
using Pmg.Application;
using System.Security.Cryptography;

namespace Pmg.Infrastructure;

internal sealed class CoverTransfer(PmgSiteDbContext db, LocalObjectStorage source, IObjectStorage target) : ICoverTransfer
{
    public async Task<int> RunAsync(bool dryRun, TextWriter report, CancellationToken ct)
    {
        if (target is not S3ObjectStorage) throw new InvalidOperationException("Set Storage:Provider to S3 for transfer.");
        var failures = 0;
        await foreach (var row in db.NewsImages.AsNoTracking().OrderBy(i => i.Id)
            .Select(i => new { i.Id, i.StorageKey }).AsAsyncEnumerable().WithCancellation(ct))
        {
            string status;
            try
            {
                status = row.StorageKey == INewsImages.Key(row.Id)
                    ? await CopyAsync(source, target, row.StorageKey, dryRun, ct) : "invalid key";
            }
            catch (StorageFailure e) { status = e.Conflict ? "conflict" : "storage error"; }
            catch (IOException) { status = "read error"; }
            if (status is not ("verified" or "would copy" or "copied")) failures++;
            await report.WriteLineAsync($"{row.Id} {status}");
        }
        return failures == 0 ? 0 : 1;
    }

    internal static async Task<string> CopyAsync(IObjectStorage source, IObjectStorage target, string key,
        bool dryRun, CancellationToken ct)
    {
        await using var input = await source.OpenAsync(key, ct);
        if (input == null) return "missing";
        var digest = await SHA256.HashDataAsync(input, ct);
        var exists = await target.ExistsAsync(key, ct);
        if (!exists)
        {
            if (dryRun) return "would copy";
            input.Position = 0;
            await target.PutAsync(key, input, "image/webp", ct);
        }
        await using var remote = await target.OpenAsync(key, ct);
        if (remote == null) return "verification failed";
        var actual = await SHA256.HashDataAsync(remote, ct);
        if (!digest.SequenceEqual(actual)) return exists ? "conflict" : "verification failed";
        return exists ? "verified" : "copied";
    }
}
