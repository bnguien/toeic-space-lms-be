using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookCellDto(
    Guid AssignmentId,
    CellStatus Status,
    double? ScorePercent,
    int? RawScore,
    int? Correct,
    int? Total,
    Guid? AttemptId,
    DateTime? SubmittedAt,
    int AttemptCount,
    decimal? ManualScore = null,
    decimal? MaxScore = null,
    Guid? EffectiveSubmissionId = null,
    Guid? LatestSubmissionId = null,
    int? SubmissionCount = null,
    string? GradingStatus = null,
    bool? IsLate = null,
    bool? LatestIsGraded = null);
