using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/documents")]
[ProducesResponseType<ProblemDetails>(400)]
public sealed class DocumentsController(IDocumentService documents, IDocumentTransfers transfers) : ControllerBase
{
    [HttpGet]
    public Task<DocumentPage<DocumentItem>> List([FromQuery] DocumentQuery query, CancellationToken ct) =>
        documents.ListAsync(query, ct);

    [HttpGet("{id:guid}"), ProducesResponseType<ProblemDetails>(404)]
    public Task<DocumentItem> Detail(Guid id, CancellationToken ct) => documents.DetailAsync(id, ct);

    [HttpGet("categories")]
    public Task<CategoryDto[]> Categories(CancellationToken ct) => documents.CategoriesAsync(null, ct);

    [HttpGet("{id:guid}/download"), ProducesResponseType<FileStreamResult>(200)]
    [ProducesResponseType<ProblemDetails>(404), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await transfers.DownloadAsync(null, id, ct);
        Response.RegisterForDisposeAsync(file.Data);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Data, file.ContentType, file.Name);
    }
}
