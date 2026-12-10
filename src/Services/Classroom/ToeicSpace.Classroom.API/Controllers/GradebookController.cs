using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetAssignmentPublication;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportAdminClassReport;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportClassGradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetAdminClassReport;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetClassGradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetStudentProgress;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

/// <summary>Gradebook for staff: Admin sees every class, a Teacher only the classes they currently teach.</summary>
[ApiController]
[Authorize(Roles = "Admin,Teacher")]
public sealed class GradebookController(ISender sender) : ControllerBase
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private Guid Actor => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw new ClassRuleException("invalid_subject", "Invalid identity.", 401);

    private string Role => User.IsInRole("Admin") ? "Admin" : "Teacher";

    private static GradebookQueryOptions Options(
        string? search, string? filter, string? sort, string? dir, int page, int pageSize) =>
        new(search, filter, sort, string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase), page, pageSize);

    [HttpGet("api/v1/classes/{classId:guid}/gradebook")]
    public Task<GradebookDto> Get(
        Guid classId, [FromQuery] string? search, [FromQuery] string? filter, [FromQuery] string? sort,
        [FromQuery] string? dir, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken ct = default) =>
        sender.Send(new GetClassGradebookQuery(classId, Actor, Role, Options(search, filter, sort, dir, page, pageSize)), ct);

    [HttpGet("api/v1/classes/{classId:guid}/gradebook/students/{studentId:guid}/progress")]
    public Task<StudentProgressDto> Progress(Guid classId, Guid studentId, CancellationToken ct) =>
        sender.Send(new GetStudentProgressQuery(classId, studentId, Actor, Role), ct);

    [HttpGet("api/v1/classes/{classId:guid}/gradebook/export")]
    public async Task<IActionResult> Export(
        Guid classId, [FromQuery] string? search, [FromQuery] string? filter, [FromQuery] string? sort,
        [FromQuery] string? dir, CancellationToken ct)
    {
        var bytes = await sender.Send(new ExportClassGradebookQuery(classId, Actor, Role, Options(search, filter, sort, dir, 1, 25)), ct);
        return File(bytes, XlsxContentType, $"so-diem-{classId:N}.xlsx");
    }

    [HttpPut("api/v1/classes/{classId:guid}/gradebook/assignments/{assignmentId:guid}/publication")]
    public async Task<IActionResult> Publish(Guid classId, Guid assignmentId, CancellationToken ct)
    {
        await sender.Send(new SetAssignmentPublicationCommand(classId, assignmentId, Actor, Role, true), ct);
        return NoContent();
    }

    [HttpDelete("api/v1/classes/{classId:guid}/gradebook/assignments/{assignmentId:guid}/publication")]
    public async Task<IActionResult> Unpublish(Guid classId, Guid assignmentId, CancellationToken ct)
    {
        await sender.Send(new SetAssignmentPublicationCommand(classId, assignmentId, Actor, Role, false), ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Roles = "Admin")]
public sealed class AdminGradebookController(ISender sender) : ControllerBase
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("api/v1/admin/gradebook/classes")]
    public Task<ClassReportDto> Report(
        [FromQuery] string? search, [FromQuery] ClassStatus? status, [FromQuery] string? sort,
        [FromQuery] string? dir, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken ct = default) =>
        sender.Send(new GetAdminClassReportQuery(
            search, status, sort, string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase), page, pageSize), ct);

    [HttpGet("api/v1/admin/gradebook/classes/export")]
    public async Task<IActionResult> Export(
        [FromQuery] string? search, [FromQuery] ClassStatus? status, [FromQuery] string? sort,
        [FromQuery] string? dir, CancellationToken ct) =>
        File(await sender.Send(new ExportAdminClassReportQuery(
            search, status, sort, string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase)), ct),
            XlsxContentType, "bao-cao-lop.xlsx");
}

/// <summary>Student self-service. The student id always comes from the token, never from the request.</summary>
[ApiController]
[Authorize(Roles = "User")]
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
