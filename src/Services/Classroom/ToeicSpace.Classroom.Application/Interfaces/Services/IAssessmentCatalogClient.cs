using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

/// <summary>
/// Assessment as seen by Classroom: the public catalog (what learners can take) and the question pool that class
/// practice is drawn from. Pool calls act as the signed-in teacher.
/// </summary>
/// <remarks>Every call throws a 503 <c>assessment_unavailable</c> ClassRuleException when Assessment is unreachable.</remarks>
public interface IAssessmentCatalogClient
{
    /// <returns>Null when the source does not exist or is not published.</returns>
    Task<AssessmentSourceDto?> GetPublishedSourceAsync(AssignmentKind kind, Guid sourceId, CancellationToken ct);

    /// <param name="usedSetIds">Practice sets the class already got; their questions are left out.</param>
    Task<PracticePoolDto> GetPracticePoolAsync(int part, IReadOnlyList<int> levels,
        IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct);

    /// <summary>Draws a new published practice set for one assignment.</summary>
    /// <exception cref="ToeicSpace.Classroom.Domain.Exceptions.ClassRuleException">
    /// 409 <c>practice_pool_short</c> when fewer questions are left than asked.
    /// </exception>
    Task<AssessmentSourceDto> DrawPracticeSetAsync(string title, PracticeDrawInput draw,
        IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct);
}
