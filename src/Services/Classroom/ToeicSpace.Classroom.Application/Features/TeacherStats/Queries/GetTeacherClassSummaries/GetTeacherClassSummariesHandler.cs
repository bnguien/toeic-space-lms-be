using ToeicSpace.Classroom.Application.DTOs.TeacherStats;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;

namespace ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeacherClassSummaries;

public sealed class GetTeacherClassSummariesHandler(ITeacherStatsReader reader, TimeProvider clock)
    : IRequestHandler<GetTeacherClassSummariesQuery, IReadOnlyList<TeacherClassSummaryDto>>
{
    public async Task<IReadOnlyList<TeacherClassSummaryDto>> Handle(GetTeacherClassSummariesQuery request,
        CancellationToken ct)
    {
        var classIds = await reader.GetCurrentClassIdsAsync(request.TeacherId, ct);
        return await reader.GetClassSummariesAsync(classIds, clock.GetUtcNow().UtcDateTime, ct);
    }
}
