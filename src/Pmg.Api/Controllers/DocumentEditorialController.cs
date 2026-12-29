using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/admin/documents"), Authorize(Policy = "NewsDesk")]
[ProducesResponseType<ProblemDetails>(400), ProducesResponseType<ProblemDetails>(401)]
[ProducesResponseType<ProblemDetails>(403), ProducesResponseType<ProblemDetails>(404)]
[ProducesResponseType<ProblemDetails>(409)]
public sealed class DocumentEditorialController(IDocumentService documents, IDocumentTransfers transfers) : ControllerBase
{
    private DocumentActor Actor => DocumentActor.From(User);

    [HttpGet]
    public Task<DocumentPage<DocumentEditorialItem>> List([FromQuery] DocumentEditorialQuery query, CancellationToken ct) =>
        documents.DeskAsync(Actor, query, ct);

    [HttpGet("{id:guid}")]
    public Task<DocumentEditorialDetail> Read(Guid id, CancellationToken ct) => documents.ReadAsync(Actor, id, ct);

    [HttpPost, ProducesResponseType<DocumentEditorialDetail>(201)]
    public async Task<IActionResult> Create(DocumentInput input, CancellationToken ct)
    {
        var item = await documents.CreateAsync(Actor, input, ct);
        return CreatedAtAction(nameof(Read), new { item.Id }, item);
    }

    [HttpPut("{id:guid}"), ProducesResponseType(204)]
    public Task<IActionResult> Edit(Guid id, EditDocument input, CancellationToken ct) =>
        Change(id, input.Version, DocumentAction.Edit, ct, input.Content);

    [HttpPost("{id:guid}/submit"), ProducesResponseType(204)]
    public Task<IActionResult> Submit(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, DocumentAction.Submit, ct);

    [HttpPost("{id:guid}/draft"), ProducesResponseType(204)]
    public Task<IActionResult> Draft(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, DocumentAction.Draft, ct);

    [HttpPost("{id:guid}/return"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Return(Guid id, ReturnDocument input, CancellationToken ct) =>
        Change(id, input.Version, DocumentAction.Return, ct, comment: input.Comment);

    [HttpPost("{id:guid}/publish"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Publish(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, DocumentAction.Publish, ct);

    [HttpPost("{id:guid}/archive"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Archive(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, DocumentAction.Archive, ct);

    private async Task<IActionResult> Change(Guid id, Guid version, DocumentAction action, CancellationToken ct,
        DocumentInput? content = null, string? comment = null)
    {
        await documents.ChangeAsync(Actor, id, version, action, ct, content, comment);
        return NoContent();
    }

    [HttpGet("categories"), Authorize(Policy = "Administration")]
    public Task<CategoryDto[]> Categories(CancellationToken ct) => documents.CategoriesAsync(Actor, ct);

    [HttpPost("categories"), Authorize(Policy = "Administration"), ProducesResponseType<CategoryDto>(201)]
    public async Task<IActionResult> CreateCategory(CategoryInput input, CancellationToken ct) =>
        StatusCode(201, await documents.CategoryAsync(Actor, null, input, ct));

    [HttpPut("categories/{id:guid}"), Authorize(Policy = "Administration")]
    public Task<CategoryDto> UpdateCategory(Guid id, CategoryInput input, CancellationToken ct) =>
        documents.CategoryAsync(Actor, id, input, ct);

    [HttpGet("{id:guid}/download"), ProducesResponseType<FileStreamResult>(200)]
    [ProducesResponseType<ProblemDetails>(404), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await transfers.DownloadAsync(Actor, id, ct);
        Response.RegisterForDisposeAsync(file.Data);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Data, file.ContentType, file.Name);
    }

    [HttpPost("files"), Consumes("multipart/form-data"), DocumentRequest]
    [ProducesResponseType<UploadedDocument>(201), ProducesResponseType<ProblemDetails>(413)]
    [ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (Request.Form.Files.Count != 1) throw new DocumentError(400, "Expected one file.");
        await using var data = file.OpenReadStream();
        return StatusCode(201, await transfers.UploadAsync(Actor, data, file.FileName, file.ContentType, ct));
    }
}
