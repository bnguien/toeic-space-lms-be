using ToeicSpace.Assessment.Application.DTOs.PracticeSets;

namespace ToeicSpace.Assessment.Application.Features.PracticeSets.Queries.GetPracticePool;

/// <param name="Levels">Level filter (1-5); empty = every question of the Part.</param>
/// <param name="ExcludeSetIds">Sets whose questions must not be drawn again (the class's earlier practice).</param>
public sealed record GetPracticePoolQuery(
    ToeicPart Part,
    IReadOnlyList<int>? Levels = null,
    IReadOnlyList<Guid>? ExcludeSetIds = null) : IRequest<PracticePoolDto>;
