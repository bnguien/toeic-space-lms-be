using ToeicSpace.Assessment.Application.Interfaces.Persistence;

namespace ToeicSpace.Assessment.Application.Gradebook;

public enum GradebookSourceKind
{
    Test,
    PracticeSet
}

public sealed record GradebookSourceRef(GradebookSourceKind Kind, Guid Id);

public sealed record GradebookAttemptsRequest(
    Guid[] UserIds,
    GradebookSourceRef[] Sources,
    DateTime? From,
    DateTime? To);

public sealed record GradebookAttemptDto(
    Guid AttemptId,
    Guid UserId,
    Guid? TestId,
    Guid? PracticeSetId,
    AttemptMode Mode,
    string Title,
    DateTime StartTime,
    DateTime? EndTime,
    int DurationSeconds,
    int TotalScore,
    int ListeningScore,
    int ReadingScore,
    int TotalCorrect,
    int TotalQuestions);

public sealed record GetGradebookAttemptsQuery(GradebookAttemptsRequest Request)
    : IRequest<IReadOnlyList<GradebookAttemptDto>>;

public sealed class GetGradebookAttemptsValidator : AbstractValidator<GetGradebookAttemptsQuery>
{
    public const int MaxUsers = 500;
    public const int MaxSources = 200;

    public GetGradebookAttemptsValidator()
    {
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.UserIds)
            .NotNull().Must(ids => ids is { Length: > 0 and <= MaxUsers })
            .WithMessage($"UserIds must contain 1-{MaxUsers} ids.");
        RuleFor(x => x.Request.Sources)
            .NotNull().Must(sources => sources is { Length: > 0 and <= MaxSources })
            .WithMessage($"Sources must contain 1-{MaxSources} items.");
        RuleFor(x => x.Request).Must(r => r.From is null || r.To is null || r.From <= r.To)
            .WithMessage("From must not be after To.");
    }
}

/// <summary>
/// Raw completed attempts for a bounded set of users and sources. Callers (Classroom) are responsible for
/// deciding which users may be asked about; nothing here is exposed to end users directly.
/// </summary>
public sealed class GetGradebookAttemptsHandler(IAssessmentDbContext context)
    : IRequestHandler<GetGradebookAttemptsQuery, IReadOnlyList<GradebookAttemptDto>>
{
    public const int MaxRows = 20000;

    public async Task<IReadOnlyList<GradebookAttemptDto>> Handle(
        GetGradebookAttemptsQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var userIds = request.UserIds.Distinct().ToArray();
        var testIds = request.Sources.Where(s => s.Kind == GradebookSourceKind.Test)
            .Select(s => s.Id).Distinct().ToArray();
        var setIds = request.Sources.Where(s => s.Kind == GradebookSourceKind.PracticeSet)
            .Select(s => s.Id).Distinct().ToArray();

        var attempts = context.ToeicAttempts.AsNoTracking()
            .Where(a => a.Status == AttemptStatus.Completed && userIds.Contains(a.UserId))
            .Where(a => (a.TestId != null && testIds.Contains(a.TestId.Value))
                     || (a.PracticeSetId != null && setIds.Contains(a.PracticeSetId.Value)));

        if (request.From is { } from) attempts = attempts.Where(a => a.StartTime >= from);
        if (request.To is { } to) attempts = attempts.Where(a => a.StartTime <= to);

        return await attempts
            .OrderBy(a => a.StartTime)
            .Take(MaxRows)
            .Select(a => new GradebookAttemptDto(
                a.Id, a.UserId, a.TestId, a.PracticeSetId, a.Mode, a.Title, a.StartTime, a.EndTime,
                a.DurationSeconds, a.TotalScore, a.ListeningScore, a.ReadingScore, a.TotalCorrect, a.TotalQuestions))
            .ToListAsync(cancellationToken);
    }
}
