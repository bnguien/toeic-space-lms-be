using ToeicSpace.Classroom.Application.DTOs.TeacherStats;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface ITeacherStatsReader
{
    /// <summary>Classes the teacher currently teaches (not archived or deleted).</summary>
    Task<IReadOnlyList<Guid>> GetCurrentClassIdsAsync(Guid teacherId, CancellationToken ct);

    Task<TeachingStatsDto> GetStatsAsync(IReadOnlyCollection<Guid> classIds, DateTime? from, DateTime? to, DateTime now,
        CancellationToken ct);

    Task<IReadOnlyList<TeacherClassSummaryDto>> GetClassSummariesAsync(IReadOnlyCollection<Guid> classIds, DateTime now,
        CancellationToken ct);
}
