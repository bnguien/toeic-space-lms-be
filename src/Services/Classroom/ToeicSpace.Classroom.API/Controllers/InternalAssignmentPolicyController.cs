using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Internal;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentWorkPolicy;

namespace ToeicSpace.Classroom.API.Controllers;

[ApiController]
[AllowAnonymous]
[InternalApiKey]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/v1/internal/assignment-policies")]
public sealed class InternalAssignmentPolicyController(ISender sender) : ControllerBase
{
    [HttpGet("{assignmentId:guid}")]
    public Task<AssignmentWorkPolicyDto> Get(Guid assignmentId, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return sender.Send(new GetAssignmentWorkPolicyQuery(assignmentId), ct);
    }
}
