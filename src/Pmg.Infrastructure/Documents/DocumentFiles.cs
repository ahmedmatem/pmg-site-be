using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Infrastructure;

internal sealed class DocumentFiles(PmgSiteDbContext db, IObjectStorage storage, ILogger<DocumentFiles> log)
    : IDocumentFiles
{
    private static DocumentError Unavailable() => new(503, "Document service unavailable.");

    public async Task StoreAsync(DocumentFile file, Stream data, CancellationToken ct)
    {
        // Never replace a missing historical object. Both providers enforce create-only writes.
        if (await db.DocumentFiles.AnyAsync(f => f.StorageKey == file.StorageKey, ct)) throw Unavailable();
        try { await storage.PutAsync(file.StorageKey, data, file.ContentType, ct); }
        catch (StorageFailure) { throw Unavailable(); }

        var committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.DocumentFiles.Add(file);
            await db.SaveChangesAsync(ct);
            committing = true;
            await tx.CommitAsync(ct);
        }
        catch (Exception)
        {
            // Once COMMIT was sent a disconnected client cannot establish the outcome.
            if (committing)
                log.LogWarning("Reconcile uncertain document commit {UploadId}", file.Id);
            else
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try
                {
                    if (!await db.DocumentFiles.AsNoTracking().AnyAsync(f => f.StorageKey == file.StorageKey, timeout.Token))
                        await storage.DeleteAsync(file.StorageKey, timeout.Token);
                }
                catch (Exception) { log.LogWarning("Reconcile incomplete upload {UploadId}", file.Id); }
            }
            ct.ThrowIfCancellationRequested();
            throw Unavailable();
        }
    }

    public async Task<Stream> OpenAsync(DocumentFile file, CancellationToken ct)
    {
        Stream? data = null;
        try
        {
            data = await storage.OpenAsync(file.StorageKey, ct);
            if (data == null || !data.CanSeek || data.Length != file.Size ||
                Convert.ToHexString(await SHA256.HashDataAsync(data, ct)) != file.Sha256)
                throw Unavailable();
            data.Position = 0;
            var result = data;
            data = null;
            return result;
        }
        catch (Exception e) when (e is IOException or StorageFailure) { throw Unavailable(); }
        finally { if (data != null) await data.DisposeAsync(); }
    }
}
