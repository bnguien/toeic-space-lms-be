namespace ToeicSpace.Assessment.Application.DTOs.PracticeSets;

/// <param name="Available">Questions that can still be drawn for the chosen levels (all levels when none is chosen).</param>
/// <param name="Levels">Every level the Part has, with what is still available in it.</param>
public sealed record PracticePoolDto(int Available, IReadOnlyList<PracticePoolLevelDto> Levels);

public sealed record PracticePoolLevelDto(int Level, int? TargetScore, int Available);
