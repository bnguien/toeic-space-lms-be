using ToeicSpace.Classroom.API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.Application.DTOs.TeacherStats;
using ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeacherClassSummaries;
using ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeachingStats;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

/// <summary>Figures for the teacher workspace: stats per period and quick numbers for each class card.</summary>
[ApiController]
[Route("api/v1/teachers/me")]
[Authorize(Policy = AuthorizationPolicies.TeachingSelf)]
public sealed class TeacherStatsController(ISender sender) : ControllerBase
{
    private Guid TeacherId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);

    /// <param name="classId">Limit to one current class; omit for all.</param>
    /// <param name="from">Inclusive UTC start; omit with <paramref name="to"/> for all time.</param>
    /// <param name="to">Exclusive UTC end.</param>
    [HttpGet("teaching-stats")]
    public Task<TeachingStatsDto> Stats([FromQuery] Guid? classId, [FromQuery] DateTime? from,
        [FromQuery] DateTime? to, CancellationToken ct) =>
        sender.Send(new GetTeachingStatsQuery(TeacherId, classId, from, to), ct);

    [HttpGet("class-summaries")]
    public Task<IReadOnlyList<TeacherClassSummaryDto>> ClassSummaries(CancellationToken ct) =>
        sender.Send(new GetTeacherClassSummariesQuery(TeacherId), ct);
}
