namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record SavedAssignmentGradeDto(AssignmentSubmissionDto Submission, Guid? EffectiveSubmissionId,
    decimal MaxScore, bool IsGradePublished);
