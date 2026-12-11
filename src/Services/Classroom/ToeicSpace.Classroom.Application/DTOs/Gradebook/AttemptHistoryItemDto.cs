namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record AttemptHistoryItemDto(
    Guid AttemptId,
    Guid AssignmentId,
    string AssignmentTitle,
    string Title,
    DateTime SubmittedAt,
    bool IsLate,
    bool ScoreVisible,
    double? ScorePercent,
    int? RawScore,
    int? Correct,
    int? Total,
    int DurationSeconds);
