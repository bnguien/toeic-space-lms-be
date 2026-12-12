namespace ToeicSpace.Assessment.Application.DTOs.Attempts;

public sealed record AssignmentAttemptUsageDto(int UsedAttempts, Guid? ActiveAttemptId);
