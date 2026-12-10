using ToeicSpace.Classroom.Application.Common.Time;
using ToeicSpace.Classroom.Application.DTOs.TeacherStats;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeachingStats;

public sealed class GetTeachingStatsHandler(ITeacherStatsReader reader, TimeProvider clock)
    : IRequestHandler<GetTeachingStatsQuery, TeachingStatsDto>
{
    public async Task<TeachingStatsDto> Handle(GetTeachingStatsQuery request, CancellationToken ct)
    {
        var classIds = await reader.GetCurrentClassIdsAsync(request.TeacherId, ct);
        if (request.ClassId is { } classId)
        {
            if (!classIds.Contains(classId))
                throw new ClassRuleException("forbidden_class", "You are not assigned to this class.", 403);
            classIds = [classId];
        }

        return await reader.GetStatsAsync(classIds, UtcTime.Normalize(request.From), UtcTime.Normalize(request.To),
            clock.GetUtcNow().UtcDateTime, ct);
    }
}
