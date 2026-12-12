using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFeedback;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.SubmitAssignmentFiles;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyAssignmentSubmissions;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.UploadAssignmentFile;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.RemoveAssignmentFile;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFiles;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.DownloadAssignmentFile;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.API.Contracts.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.StartAssignmentAttempt;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentAttemptStatus;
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
[Authorize(Policy = AuthorizationPolicies.AssignmentReadOwn)]
public sealed class StudentClassAssignmentsController(ISender sender) : ControllerBase
{
    private Guid StudentId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);

    [HttpGet]
    public Task<IReadOnlyList<StudentAssignmentDto>> List(Guid classId, CancellationToken ct) =>
        sender.Send(new GetMyClassAssignmentsQuery(StudentId, classId), ct);

    [HttpGet("{assignmentId:guid}/attempts/status")]
    public Task<AssignmentAttemptStatusDto> AttemptStatus(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentAttemptStatusQuery(StudentId, classId, assignmentId), ct);

    [HttpPost("{assignmentId:guid}/attempts")]
    public async Task<StartAssignmentAttemptResponse> StartAttempt(Guid classId, Guid assignmentId, CancellationToken ct) =>
        new(await sender.Send(new StartAssignmentAttemptCommand(StudentId, classId, assignmentId), ct));

    [HttpGet("{assignmentId:guid}/launch-url")]
    public Task<AssignmentLaunchDto> LaunchUrl(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentLaunchUrlQuery(StudentId, classId, assignmentId), ct);

    [HttpGet("{assignmentId:guid}/attachments")]
    public Task<IReadOnlyList<AssignmentFileDto>> Attachments(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentFilesQuery(classId, assignmentId, StudentId, false, false), ct);

    [HttpPost("{assignmentId:guid}/submission-files")]
    [RequestSizeLimit(AssignmentWorkService.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = AssignmentWorkService.MaxUploadRequestBytes)]
    public async Task<AssignmentFileDto> Upload(Guid classId, Guid assignmentId, IFormFile file, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return await sender.Send(new UploadAssignmentFileCommand(classId, assignmentId, StudentId, false, false,
            file.FileName, file.ContentType, file.Length, content), ct);
    }

    [HttpDelete("{assignmentId:guid}/submission-files/{fileId:guid}")]
    public async Task<IActionResult> Remove(Guid classId, Guid assignmentId, Guid fileId, CancellationToken ct)
    {
        await sender.Send(new RemoveAssignmentFileCommand(classId, assignmentId, fileId, StudentId, false, false), ct);
        return NoContent();
    }

    [HttpGet("{assignmentId:guid}/files/{fileId:guid}/download")]
    public async Task<AssignmentFileDownloadResponse> Download(Guid classId, Guid assignmentId, Guid fileId, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return new(await sender.Send(new DownloadAssignmentFileQuery(classId, assignmentId, fileId, StudentId, false, false), ct));
    }

    [HttpGet("{assignmentId:guid}/submissions")]
    public Task<AssignmentSubmissionHistoryDto> Submissions(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetMyAssignmentSubmissionsQuery(classId, assignmentId, StudentId), ct);

    [HttpPost("{assignmentId:guid}/submissions")]
    public Task<AssignmentSubmissionDto> Submit(Guid classId, Guid assignmentId, SubmitAssignmentFilesRequest request,
        CancellationToken ct) => sender.Send(new SubmitAssignmentFilesCommand(classId, assignmentId,
            StudentId, request.RequestId, request.FileIds), ct);
    [HttpGet("{assignmentId:guid}/feedback")]
    public Task<AssignmentFeedbackDto?> Feedback(Guid classId, Guid assignmentId, CancellationToken ct) =>
        sender.Send(new GetAssignmentFeedbackQuery(classId, assignmentId, StudentId, StudentId, false, false), ct);
}
