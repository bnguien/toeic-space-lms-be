using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

/// <summary>Published assignments of a class the student is enrolled in.</summary>
[ApiController]
[Route("api/v1/classes/me/enrolled/{classId:guid}/assignments")]
[Authorize(Roles = "User")]
public sealed class StudentClassAssignmentsController(ISender sender) : ControllerBase
{
    private Guid StudentId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);

    [HttpGet]
    public Task<IReadOnlyList<StudentAssignmentDto>> List(Guid classId, CancellationToken ct) =>
        sender.Send(new GetMyClassAssignmentsQuery(StudentId, classId), ct);

    [HttpGet("{assignmentId:guid}/launch-url")]
    public Task<AssignmentLaunchDto> LaunchUrl(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentLaunchUrlQuery(StudentId, classId, assignmentId), ct);
}
