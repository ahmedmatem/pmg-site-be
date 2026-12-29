using System.Security.Cryptography;
using Pmg.Domain;

namespace Pmg.Application;

public sealed class DocumentTransfers(DocumentFormats formats, IDocumentRepository repository, IDocumentFiles files)
    : IDocumentTransfers
{
    public async Task<UploadedDocument> UploadAsync(DocumentActor actor, Stream data, string name, string mime, CancellationToken ct)
    {
        var safe = formats.CheckName(name, mime);
        using var buffer = new MemoryStream();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var chunk = new byte[65536];
        int read;
        while ((read = await data.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > formats.MaxBytes) throw new DocumentError(413, "File too large.");
            hash.AppendData(chunk, 0, read);
            buffer.Write(chunk, 0, read);
        }
        await formats.ValidateAsync(buffer, safe, ct);
        buffer.Position = 0;
        var file = new DocumentFile
        {
            OwnerId = actor.Id, StorageKey = $"documents/{Guid.NewGuid():N}.bin",
            Name = safe, ContentType = mime.ToLowerInvariant(), Size = buffer.Length,
            Sha256 = Convert.ToHexString(hash.GetHashAndReset())
        };
        await files.StoreAsync(file, buffer, ct);
        return new(file.Id, file.Name, file.ContentType, file.Size);
    }

    public async Task<DocumentDownload> DownloadAsync(DocumentActor? actor, Guid documentId, CancellationToken ct)
    {
        var file = await repository.DownloadAsync(actor, documentId, ct);
        return new(await files.OpenAsync(file, ct), file.Name, file.ContentType);
    }
}
