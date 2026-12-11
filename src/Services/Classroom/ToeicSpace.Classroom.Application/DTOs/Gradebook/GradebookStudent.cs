namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookStudent(
    Guid StudentId,
    string Name,
    string Email,
    DateTime EnrolledAt);
