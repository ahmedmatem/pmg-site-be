using Microsoft.AspNetCore.Mvc;
using Pmg.Application;

namespace Pmg.Api.Controllers;

public record HealthResponse(string Status);

[ApiController]
[Route("api/v1/health")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HealthController(IDatabaseReadiness database) : ControllerBase
{
    [HttpGet]
    public HealthResponse Live() => new("healthy");

    [HttpGet("ready")]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<HealthResponse>> Ready(CancellationToken cancellationToken)
    {
        if (!await database.CanConnectAsync(cancellationToken))
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Database unavailable");
        }

        return new HealthResponse("ready");
    }
}
