using Microsoft.AspNetCore.Authorization;
using ToeicSpace.Assessment.API.Contracts;
using ToeicSpace.BuildingBlocks.Security.Internal;
using ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetGradebookAttempts;

namespace ToeicSpace.Assessment.API.Controllers;

/// <summary>
/// Internal, service-to-service only. Not authenticated by user JWT; guarded by the shared internal API key and
/// blocked at the public gateway. Classroom authorises the end user before calling it.
/// </summary>
[ApiController]
[AllowAnonymous]
[InternalApiKey]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/v1/internal/gradebook")]
public sealed class InternalGradebookController(ISender sender) : ControllerBase
{
    [HttpPost("attempts")]
    public async Task<IActionResult> Attempts(
        [FromBody] GradebookAttemptsRequest request, CancellationToken cancellationToken)
        => Ok(await sender.Send(
            new GetGradebookAttemptsQuery(request.UserIds, request.Sources, request.From, request.To),
            cancellationToken));
}
