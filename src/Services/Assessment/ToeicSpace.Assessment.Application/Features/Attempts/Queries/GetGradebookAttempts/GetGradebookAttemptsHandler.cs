using System.Linq.Expressions;
using ToeicSpace.Assessment.Application.DTOs.Gradebook;
using ToeicSpace.Assessment.Application.Interfaces.Persistence;

namespace ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetGradebookAttempts;

/// <summary>
/// Completed attempts for a bounded set of learners and assignment/source pairs. Callers (Classroom) are responsible for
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
        var attempts = context.ToeicAttempts.AsNoTracking()
            .Where(a => a.Status == AttemptStatus.Completed && a.EndTime != null && userIds.Contains(a.UserId))
            .Where(MatchAssignments(query.Sources));

        if (query.From is { } from) attempts = attempts.Where(a => a.StartTime >= from);
        if (query.To is { } to) attempts = attempts.Where(a => a.StartTime <= to);

        var rows = await attempts
            .OrderBy(a => a.StartTime)
            .Take(MaxRows + 1)
            .Select(a => new GradebookAttemptDto(
                a.Id, a.UserId, a.TestId, a.PracticeSetId, a.Mode, a.Title, a.StartTime, a.EndTime,
                a.DurationSeconds, a.TotalScore, a.ListeningScore, a.ReadingScore, a.TotalCorrect, a.TotalQuestions, a.AssignmentId, a.Status))
            .ToListAsync(cancellationToken);

        if (rows.Count > MaxRows)
            throw AppException.Conflict("The Gradebook attempt batch exceeds the result limit.", "gradebook_attempt_batch_too_large");

        return rows;
    }

    // Filter exact assignment/source pairs before the row cap. Grouping reuses one SQL IN per assessment source.
    private static Expression<Func<ToeicAttempt, bool>> MatchAssignments(IEnumerable<GradebookSourceRef> sources)
    {
        var attempt = Expression.Parameter(typeof(ToeicAttempt), "attempt");
        Expression matches = Expression.Constant(false);
        foreach (var source in sources.GroupBy(s => (s.Kind, s.Id)))
        {
            var sourceId = source.Key.Id;
            var assignmentIds = source.Select(s => s.AssignmentId).Distinct().ToArray();
            Expression<Func<ToeicAttempt, bool>> match = source.Key.Kind == GradebookSourceKind.Test
                ? a => a.AssignmentId.HasValue && assignmentIds.Contains(a.AssignmentId.Value)
                    && a.TestId == sourceId && a.PracticeSetId == null
                : a => a.AssignmentId.HasValue && assignmentIds.Contains(a.AssignmentId.Value)
                    && a.PracticeSetId == sourceId && a.TestId == null;
            matches = Expression.OrElse(matches, Expression.Invoke(match, attempt));
        }

        return Expression.Lambda<Func<ToeicAttempt, bool>>(matches, attempt);
    }
}
