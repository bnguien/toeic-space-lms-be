using ToeicSpace.Assessment.Application.DTOs.PracticeSets;

namespace ToeicSpace.Assessment.Application.Features.PracticeSets.Commands.DrawPracticeSet;

/// <summary>
/// Draws <see cref="Count"/> random questions of a Part into a new published <see cref="PracticeSetKind.Assignment"/>
/// set, skipping every question of <see cref="ExcludeSetIds"/>. Passage groups stay whole, so the set can be
/// slightly larger than asked.
/// </summary>
public sealed record DrawPracticeSetCommand(
    string Title,
    ToeicPart Part,
    int Count,
    IReadOnlyList<int>? Levels = null,
    IReadOnlyList<Guid>? ExcludeSetIds = null) : IRequest<PracticeSetDetailDto>;
