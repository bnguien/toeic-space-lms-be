namespace ToeicSpace.Assessment.Application.Models.Attempts;

/// <summary>Context supplied only by the authenticated Classroom service.</summary>
public sealed record AssignmentAttemptContext(Guid AssignmentId, Guid StudentId, int? MaxAttempts);
