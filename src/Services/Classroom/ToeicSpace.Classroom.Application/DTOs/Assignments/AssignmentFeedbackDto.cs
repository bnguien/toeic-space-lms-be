namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentFeedbackDto(string Text, Guid AuthorId, DateTime UpdatedAt);
