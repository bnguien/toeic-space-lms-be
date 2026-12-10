using ToeicSpace.Assessment.Application.DTOs.Gradebook;
using ToeicSpace.Assessment.Application.Interfaces.Persistence;

namespace ToeicSpace.Assessment.Application.Features.Gradebook.Queries.GetGradebookAttempts;

/// <summary>
/// Raw completed attempts for a bounded set of users and sources. Callers (Classroom) are responsible for
/// deciding which users may be asked about; nothing here is exposed to end users directly.
/// </summary>
public sealed class GetGradebookAttemptsHandler(IAssessmentDbContext context)
    : IRequestHandler<GetGradebookAttemptsQuery, IReadOnlyList<GradebookAttemptDto>>
{
    public const int MaxRows = 20000;

    public async Task<IReadOnlyList<GradebookAttemptDto>> Handle(
        GetGradebookAttemptsQuery query,
        CancellationToken cancellationToken)
    {
        var userIds = query.UserIds.Distinct().ToArray();
        var testIds = query.Sources.Where(s => s.Kind == GradebookSourceKind.Test)
            .Select(s => s.Id).Distinct().ToArray();
        var setIds = query.Sources.Where(s => s.Kind == GradebookSourceKind.PracticeSet)
            .Select(s => s.Id).Distinct().ToArray();

        var attempts = context.ToeicAttempts.AsNoTracking()
            .Where(a => a.Status == AttemptStatus.Completed && userIds.Contains(a.UserId))
            .Where(a => (a.TestId != null && testIds.Contains(a.TestId.Value))
                     || (a.PracticeSetId != null && setIds.Contains(a.PracticeSetId.Value)));

        if (query.From is { } from) attempts = attempts.Where(a => a.StartTime >= from);
        if (query.To is { } to) attempts = attempts.Where(a => a.StartTime <= to);

        return await attempts
            .OrderBy(a => a.StartTime)
            .Take(MaxRows)
            .Select(a => new GradebookAttemptDto(
                a.Id, a.UserId, a.TestId, a.PracticeSetId, a.Mode, a.Title, a.StartTime, a.EndTime,
                a.DurationSeconds, a.TotalScore, a.ListeningScore, a.ReadingScore, a.TotalCorrect, a.TotalQuestions))
            .ToListAsync(cancellationToken);
    }
}
