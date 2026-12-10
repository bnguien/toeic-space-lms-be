using ToeicSpace.Assessment.Application.DTOs.PracticeSets;
using ToeicSpace.Assessment.Application.Interfaces.Persistence;
using ToeicSpace.Assessment.Application.Models.Attempts;
using ToeicSpace.Assessment.Application.Services.Attempts;

namespace ToeicSpace.Assessment.Application.Services;

/// <summary>
/// The questions a class practice is drawn from: Active questions of one Part, tagged with the levels of the
/// published Level sets that contain them, minus the questions of the excluded sets (what the class already got).
/// A passage group is excluded as a whole as soon as one of its questions was used.
/// </summary>
public sealed class PracticePool(IAssessmentDbContext context)
{
    public sealed record Question(Guid Id, Guid? PassageId, IReadOnlySet<int> Levels);

    public sealed record LevelInfo(int Level, int? TargetScore);

    public sealed record Snapshot(IReadOnlyList<Question> Available, IReadOnlyList<LevelInfo> Levels)
    {
        public IReadOnlyList<Question> For(IReadOnlyCollection<int> levels) => levels.Count == 0
            ? Available
            : Available.Where(question => question.Levels.Overlaps(levels)).ToList();

        public PracticePoolDto ToDto(IReadOnlyCollection<int> levels) => new(
            For(levels).Count,
            Levels.Select(level => new PracticePoolLevelDto(
                level.Level,
                level.TargetScore,
                Available.Count(question => question.Levels.Contains(level.Level)))).ToList());
    }

    public async Task<Snapshot> ReadAsync(
        ToeicPart part,
        IReadOnlyCollection<Guid> excludeSetIds,
        CancellationToken cancellationToken)
    {
        var questions = await context.ToeicQuestions.AsNoTracking()
            .Where(question => question.Part == part && question.Status == ContentStatus.Active)
            .OrderBy(question => question.TestId)
            .ThenBy(question => question.QuestionNumber)
            .ThenBy(question => question.OrderIndex)
            .ThenBy(question => question.Id)
            .Select(question => new { question.Id, question.PassageId })
            .ToListAsync(cancellationToken);

        var levelSets = await context.ToeicPracticeSets.AsNoTracking()
            .Where(set => set.Part == part && set.Kind == PracticeSetKind.Level
                && set.Status == ContentStatus.Active && set.Level != null)
            .Select(set => new { set.Id, Level = set.Level!.Value, set.TargetScore })
            .ToListAsync(cancellationToken);
        var levelOfSet = levelSets.ToDictionary(set => set.Id, set => set.Level);
        var levelSetIds = levelOfSet.Keys.ToList();
        var tags = await context.ToeicPracticeSetItems.AsNoTracking()
            .Where(item => levelSetIds.Contains(item.PracticeSetId))
            .Select(item => new { item.QuestionId, item.PracticeSetId })
            .ToListAsync(cancellationToken);
        var levelsOf = tags
            .GroupBy(tag => tag.QuestionId)
            .ToDictionary(group => group.Key, group => (IReadOnlySet<int>)group
                .Select(tag => levelOfSet[tag.PracticeSetId]).ToHashSet());

        var used = excludeSetIds.Count == 0
            ? new HashSet<Guid>()
            : (await context.ToeicPracticeSetItems.AsNoTracking()
                .Where(item => excludeSetIds.Contains(item.PracticeSetId))
                .Select(item => item.QuestionId)
                .ToListAsync(cancellationToken)).ToHashSet();
        var usedPassages = questions
            .Where(question => question.PassageId.HasValue && used.Contains(question.Id))
            .Select(question => question.PassageId!.Value)
            .ToHashSet();

        var available = questions
            .Where(question => !used.Contains(question.Id)
                && !(question.PassageId is { } passageId && usedPassages.Contains(passageId)))
            .Select(question => new Question(
                question.Id,
                question.PassageId,
                levelsOf.GetValueOrDefault(question.Id) ?? new HashSet<int>()))
            .ToList();
        var levels = levelSets
            .GroupBy(set => set.Level)
            .OrderBy(group => group.Key)
            .Select(group => new LevelInfo(group.Key, group.Min(set => set.TargetScore)))
            .ToList();
        return new Snapshot(available, levels);
    }

    /// <summary>
    /// Whole passage groups in random order until <paramref name="count"/> questions are reached.
    /// Null when the pool holds fewer questions than asked.
    /// </summary>
    public static IReadOnlyList<Guid>? Draw(IReadOnlyList<Question> pool, int count, Random random)
    {
        if (pool.Count < count)
        {
            return null;
        }

        var candidates = pool.Select(question => new SelectionCandidate(question.Id, question.PassageId)).ToList();
        return PracticeSelectionPlanner.Plan(
            candidates, PracticeSelection.Random, count, new HashSet<Guid>(), new HashSet<Guid>(), random);
    }
}
