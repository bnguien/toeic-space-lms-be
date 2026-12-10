using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.ChangeAssignmentStatus;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.DeleteAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.UpdateAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignmentById;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetPracticePool;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

/// <summary>Assignments of one class, managed by an Admin or the class's current teacher.</summary>
[ApiController]
[Route("api/v1/classes/{classId:guid}/assignments")]
[Authorize(Policy = "AdminOrTeacher")]
public sealed class ClassAssignmentsController(ISender sender) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id
        : throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);

    private bool IsAdmin => User.IsInRole("Admin");

    [HttpGet]
    public Task<IReadOnlyList<ClassAssignmentDto>> List(Guid classId, CancellationToken ct) =>
        sender.Send(new GetClassAssignmentsQuery(classId, UserId, IsAdmin), ct);

    /// <summary>Questions of a Part still drawable for this class (<c>?part=5&amp;levels=2&amp;levels=3</c>).</summary>
    [HttpGet("practice-pool")]
    public Task<PracticePoolDto> PracticePool(Guid classId, [FromQuery] int part, [FromQuery] int[]? levels,
        CancellationToken ct) =>
        sender.Send(new GetPracticePoolQuery(classId, part, levels ?? [], UserId, IsAdmin), ct);

    [HttpGet("{assignmentId:guid}")]
    public Task<ClassAssignmentDto> Get(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetClassAssignmentByIdQuery(classId, assignmentId, UserId, IsAdmin), ct);

    [HttpPost]
    public async Task<ActionResult<ClassAssignmentDto>> Create(Guid classId, CreateAssignmentCommand command,
        CancellationToken ct)
    {
        command.ClassId = classId;
        command.ActorId = UserId;
        command.IsAdmin = IsAdmin;
        var result = await sender.Send(command, ct);
        return CreatedAtAction(nameof(Get), new { classId, assignmentId = result.Id }, result);
    }

    [HttpPut("{assignmentId:guid}")]
    public Task<ClassAssignmentDto> Update(Guid classId, Guid assignmentId, UpdateAssignmentCommand command,
        CancellationToken ct)
    {
        command.ClassId = classId;
        command.AssignmentId = assignmentId;
        command.ActorId = UserId;
        command.IsAdmin = IsAdmin;
        return sender.Send(command, ct);
    }

    [HttpPatch("{assignmentId:guid}/status")]
    public Task<ClassAssignmentDto> Status(Guid classId, Guid assignmentId, ChangeAssignmentStatusCommand command,
        CancellationToken ct)
    {
        command.ClassId = classId;
        command.AssignmentId = assignmentId;
        command.ActorId = UserId;
        command.IsAdmin = IsAdmin;
        return sender.Send(command, ct);
    }

    [HttpDelete("{assignmentId:guid}")]
    public async Task<IActionResult> Delete(Guid classId, Guid assignmentId, CancellationToken ct)
    {
        await sender.Send(new DeleteAssignmentCommand(classId, assignmentId, UserId, IsAdmin), ct);
        return NoContent();
    }
}
