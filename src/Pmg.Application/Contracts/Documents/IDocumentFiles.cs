using Pmg.Domain;

namespace Pmg.Application;

public interface IDocumentFiles
{
    Task StoreAsync(DocumentFile file, Stream data, CancellationToken ct);
    Task<Stream> OpenAsync(DocumentFile file, CancellationToken ct);
}

public sealed record DocumentDownload(Stream Data, string Name, string ContentType);

public interface IDocumentTransfers
{
    Task<UploadedDocument> UploadAsync(DocumentActor actor, Stream data, string name, string mime, CancellationToken ct);
    Task<DocumentDownload> DownloadAsync(DocumentActor? actor, Guid documentId, CancellationToken ct);
}
