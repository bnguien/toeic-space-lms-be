namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentSubmissionHistoryDto(int? MaxAttempts, int UsedAttempts, int? RemainingAttempts,
    bool CanSubmit, bool CanUpload, string Status, IReadOnlyList<AssignmentSubmissionDto> Versions,
    IReadOnlyList<AssignmentFileDto> PendingFiles, bool IsGradePublished = false,
    Guid? EffectiveSubmissionId = null, decimal? MaxScore = null);
