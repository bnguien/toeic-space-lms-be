namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentSubmissionGradeDto(decimal Score, Guid GradedBy, DateTime GradedAt,
    AssignmentFeedbackDto? Feedback);
