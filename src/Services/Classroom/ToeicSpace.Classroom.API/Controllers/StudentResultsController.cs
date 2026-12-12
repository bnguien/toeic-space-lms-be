using ToeicSpace.Classroom.API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

/// <summary>Student self-service. The student id always comes from the token, never from the request.</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.LearningReadOwn)]
public sealed class StudentResultsController(ISender sender) : ControllerBase
{
    [HttpGet("api/v1/students/me/classes/{classId:guid}/results")]
    public Task<StudentProgressDto> Results(Guid classId, CancellationToken ct)
    {
        var id = Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var parsed)
            ? parsed : throw new ClassRuleException("invalid_subject", "Invalid identity.", 401);
        return sender.Send(new GetMyClassResultsQuery(classId, id), ct);
    }
}
