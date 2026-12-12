namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentSubmissionRosterRow(Guid StudentId, string Name, int UsedAttempts,
    DateTime? LastSubmittedAt, string Status, Guid? LatestSubmissionId = null,
    bool LatestIsGraded = false, Guid? EffectiveSubmissionId = null);
