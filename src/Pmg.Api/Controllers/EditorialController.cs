using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pmg.Application;
using Pmg.Domain;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/admin/news"), Authorize(Policy = "NewsDesk")]
[ProducesResponseType<ProblemDetails>(400), ProducesResponseType<ProblemDetails>(401)]
[ProducesResponseType<ProblemDetails>(403), ProducesResponseType<ProblemDetails>(404)]
[ProducesResponseType<ProblemDetails>(409)]
public sealed class EditorialController(INewsService news) : ControllerBase
{
    private NewsActor Actor => NewsActor.From(User);

    [HttpGet]
    public Task<NewsPage<EditorialItem>> List([FromQuery] EditorialQuery query, CancellationToken ct) =>
        news.DeskAsync(Actor, query, ct);

    [HttpGet("{id:guid}")]
    public Task<EditorialDetail> Read(Guid id, CancellationToken ct) => news.ReadAsync(Actor, id, ct);

    [HttpPost, ProducesResponseType<EditorialDetail>(201)]
    public async Task<IActionResult> Create(NewsInput input, CancellationToken ct)
    {
        var item = await news.CreateAsync(Actor, input, ct);
        return CreatedAtAction(nameof(Read), new { item.Id }, item);
    }

    [HttpPut("{id:guid}"), ProducesResponseType(204)]
    public Task<IActionResult> Edit(Guid id, EditNews input, CancellationToken ct) =>
        Change(id, input.Version, NewsAction.Edit, ct, input.Content);

    [HttpPost("{id:guid}/submit"), ProducesResponseType(204)]
    public Task<IActionResult> Submit(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, NewsAction.Submit, ct);

    [HttpPost("{id:guid}/draft"), ProducesResponseType(204)]
    public Task<IActionResult> Draft(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, NewsAction.Draft, ct);

    [HttpPost("{id:guid}/return"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Return(Guid id, ReturnNews input, CancellationToken ct) =>
        Change(id, input.Version, NewsAction.Return, ct, comment: input.Comment);

    [HttpPost("{id:guid}/publish"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Publish(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, NewsAction.Publish, ct);

    [HttpPost("{id:guid}/archive"), Authorize(Policy = "Publishing"), ProducesResponseType(204)]
    public Task<IActionResult> Archive(Guid id, VersionInput input, CancellationToken ct) =>
        Change(id, input.Version, NewsAction.Archive, ct);

    private async Task<IActionResult> Change(Guid id, Guid version, NewsAction action, CancellationToken ct,
        NewsInput? content = null, string? comment = null)
    {
        await news.ChangeAsync(Actor, id, version, action, ct, content, comment);
        return NoContent();
    }

    [HttpGet("categories"), Authorize(Policy = "Administration")]
    public Task<CategoryDto[]> Categories(CancellationToken ct) => news.CategoriesAsync(Actor, ct);

    [HttpPost("categories"), Authorize(Policy = "Administration"), ProducesResponseType<CategoryDto>(201)]
    public async Task<IActionResult> CreateCategory(CategoryInput input, CancellationToken ct) =>
        StatusCode(201, await news.CategoryAsync(Actor, null, input, ct));

    [HttpPut("categories/{id:guid}"), Authorize(Policy = "Administration")]
    public Task<CategoryDto> UpdateCategory(Guid id, CategoryInput input, CancellationToken ct) =>
        news.CategoryAsync(Actor, id, input, ct);

    [HttpPost("images"), RequestSizeLimit(6 * 1024 * 1024), ProducesResponseType<ImageInfo>(201)]
    [ProducesResponseType<ProblemDetails>(413)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length is 0 or > 5 * 1024 * 1024) return Problem(statusCode: 413, title: "Invalid file size.");
        await using var input = file.OpenReadStream();
        var image = await news.UploadAsync(Actor, input, ct);
        return CreatedAtAction(nameof(Preview), new { image.Id }, image);
    }

    [HttpGet("images/{id:guid}"), ProducesResponseType<FileStreamResult>(200, "image/webp")]
    public async Task<IActionResult> Preview(Guid id, CancellationToken ct) =>
        File(await news.OpenAsync(Actor, id, ct), "image/webp");
}
