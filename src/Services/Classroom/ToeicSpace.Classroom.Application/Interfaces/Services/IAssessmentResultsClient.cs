using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

public interface IAssessmentResultsClient
{
    /// <exception cref="ToeicSpace.Classroom.Domain.Exceptions.ClassRuleException">503 when Assessment is unreachable.</exception>
    Task<IReadOnlyList<AssessmentAttempt>> GetAttemptsAsync(
        IReadOnlyCollection<Guid> userIds,
        IReadOnlyCollection<GradebookSourceRef> sources,
        CancellationToken ct);
}
