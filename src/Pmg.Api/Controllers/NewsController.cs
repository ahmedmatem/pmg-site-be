using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/news")]
[ProducesResponseType<ProblemDetails>(400)]
public sealed class NewsController(INewsService news) : ControllerBase
{
    [HttpGet]
    public Task<NewsPage<NewsItem>> List([FromQuery] NewsQuery query, CancellationToken ct) =>
        news.ListAsync(query, ct);

    [HttpGet("{slug}"), ProducesResponseType<ProblemDetails>(404)]
    public Task<NewsDetail> Detail(string slug, CancellationToken ct) => news.DetailAsync(slug, ct);

    [HttpGet("categories")]
    public Task<CategoryDto[]> Categories(CancellationToken ct) => news.CategoriesAsync(false, ct);

    [HttpGet("images/{id:guid}"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<FileStreamResult>(200, "image/webp")]
    public async Task<IActionResult> Image(Guid id, CancellationToken ct) =>
        File(await news.OpenAsync(null, id, ct), "image/webp");
}
