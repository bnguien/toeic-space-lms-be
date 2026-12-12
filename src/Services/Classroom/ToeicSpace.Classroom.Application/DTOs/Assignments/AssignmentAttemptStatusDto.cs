namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentAttemptStatusDto(int? MaxAttempts, int UsedAttempts, int? RemainingAttempts,
    Guid? ActiveAttemptId, bool CanResume, bool CanStart);
