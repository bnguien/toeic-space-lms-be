using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentFeedback;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentSubmissionGrade;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFeedback;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentSubmissionRoster;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentStudentSubmissions;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.API.Contracts.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.UploadAssignmentFile;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.RemoveAssignmentFile;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFiles;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.DownloadAssignmentFile;
using ToeicSpace.Classroom.API.Security;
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
[Authorize(Policy = AuthorizationPolicies.AssignmentManage)]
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

    [HttpGet("{assignmentId:guid}/attachments")]
    public Task<IReadOnlyList<AssignmentFileDto>> Attachments(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentFilesQuery(classId, assignmentId, UserId, true, IsAdmin), ct);

    [HttpPost("{assignmentId:guid}/attachments")]
    [RequestSizeLimit(AssignmentWorkService.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = AssignmentWorkService.MaxUploadRequestBytes)]
    public async Task<AssignmentFileDto> Upload(Guid classId, Guid assignmentId, IFormFile file, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return await sender.Send(new UploadAssignmentFileCommand(classId, assignmentId, UserId, true, IsAdmin,
            file.FileName, file.ContentType, file.Length, content), ct);
    }

    [HttpDelete("{assignmentId:guid}/attachments/{fileId:guid}")]
    public async Task<IActionResult> Remove(Guid classId, Guid assignmentId, Guid fileId, CancellationToken ct)
    {
        await sender.Send(new RemoveAssignmentFileCommand(classId, assignmentId, fileId, UserId, true, IsAdmin), ct);
        return NoContent();
    }

    [HttpGet("{assignmentId:guid}/files/{fileId:guid}/download")]
    public async Task<AssignmentFileDownloadResponse> Download(Guid classId, Guid assignmentId, Guid fileId, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return new(await sender.Send(new DownloadAssignmentFileQuery(classId, assignmentId, fileId, UserId, true, IsAdmin), ct));
    }

    [HttpGet("{assignmentId:guid}/submissions")]
    public Task<PagedResult<AssignmentSubmissionRosterRow>> SubmissionRoster(Guid classId, Guid assignmentId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        sender.Send(new GetAssignmentSubmissionRosterQuery(classId, assignmentId, UserId, IsAdmin, page, pageSize), ct);

    [HttpGet("{assignmentId:guid}/submissions/{studentId:guid}")]
    public Task<IReadOnlyList<AssignmentSubmissionDto>> StudentSubmissions(Guid classId, Guid assignmentId, Guid studentId,
        CancellationToken ct) => sender.Send(new GetAssignmentStudentSubmissionsQuery(classId, assignmentId, studentId, UserId, IsAdmin), ct);
    [HttpPut("{assignmentId:guid}/submissions/{studentId:guid}/versions/{submissionId:guid}/grade")]
    public Task<SavedAssignmentGradeDto> GradeSubmission(Guid classId, Guid assignmentId, Guid studentId, Guid submissionId,
        SaveAssignmentSubmissionGradeRequest request, CancellationToken ct) =>
        sender.Send(new SaveAssignmentSubmissionGradeCommand(classId, assignmentId, studentId, submissionId, UserId, IsAdmin,
            request.Score ?? throw new ClassRuleException("invalid_assignment_score", "Score is required."),
            request.Feedback, request.SelectEffective, request.HasFeedback), ct);

    [HttpPut("{assignmentId:guid}/students/{studentId:guid}/feedback")]
    public Task<AssignmentFeedbackDto?> SaveFeedback(Guid classId, Guid assignmentId, Guid studentId,
        SaveAssignmentFeedbackRequest request, CancellationToken ct) =>
        sender.Send(new SaveAssignmentFeedbackCommand(classId, assignmentId, studentId, UserId, IsAdmin, request.Text), ct);

    [HttpGet("{assignmentId:guid}/students/{studentId:guid}/feedback")]
    public Task<AssignmentFeedbackDto?> Feedback(Guid classId, Guid assignmentId, Guid studentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentFeedbackQuery(classId, assignmentId, studentId, UserId, true, IsAdmin), ct);
}
