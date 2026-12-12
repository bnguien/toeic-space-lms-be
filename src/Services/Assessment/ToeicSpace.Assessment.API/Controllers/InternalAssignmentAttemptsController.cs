using Microsoft.AspNetCore.Authorization;
using ToeicSpace.Assessment.API.Contracts;
using ToeicSpace.BuildingBlocks.Security.Internal;
using ToeicSpace.Assessment.Application.Features.Attempts.Commands.StartPracticeSetAttempt;
using ToeicSpace.Assessment.Application.Features.Attempts.Commands.StartTestAttempt;
using ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetAssignmentAttemptUsage;
using ToeicSpace.Assessment.Application.Models.Attempts;

namespace ToeicSpace.Assessment.API.Controllers;

[ApiController]
[AllowAnonymous]
[InternalApiKey]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/v1/internal/assignment-attempts")]
public sealed class InternalAssignmentAttemptsController(ISender sender) : ControllerBase
{
    [HttpPost("start")]
    public async Task<IActionResult> Start(AssignmentAttemptRequest request, CancellationToken ct)
    {
        if (request.AssignmentId == Guid.Empty || request.StudentId == Guid.Empty ||
            request.SourceId == Guid.Empty || !Enum.IsDefined(request.Kind))
            return BadRequest();

        var context = new AssignmentAttemptContext(request.AssignmentId, request.StudentId, request.MaxAttempts);
        var attempt = request.Kind == AttemptSourceKind.Test
            ? await sender.Send(new StartTestAttemptCommand(request.SourceId, AttemptMode.FullTest)
                { Assignment = context }, ct)
            : await sender.Send(new StartPracticeSetAttemptCommand(request.SourceId, 0)
                { Assignment = context }, ct);
        return Ok(new { attemptId = attempt.Id });
    }

    [HttpGet("{assignmentId:guid}/students/{studentId:guid}")]
    public async Task<IActionResult> Usage(Guid assignmentId, Guid studentId, CancellationToken ct) =>
        Ok(await sender.Send(new GetAssignmentAttemptUsageQuery(assignmentId, studentId), ct));
}
