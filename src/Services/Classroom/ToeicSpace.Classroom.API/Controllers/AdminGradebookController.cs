using ToeicSpace.Classroom.API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportAdminClassReport;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetAdminClassReport;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.API.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.GradebookMaintain)]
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
