using ToeicSpace.Classroom.Application.DTOs.TeacherStats;

namespace ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeachingStats;

/// <param name="ClassId">One of the teacher's current classes; null = all of them.</param>
public sealed record GetTeachingStatsQuery(Guid TeacherId, Guid? ClassId, DateTime? From, DateTime? To)
    : IRequest<TeachingStatsDto>;
