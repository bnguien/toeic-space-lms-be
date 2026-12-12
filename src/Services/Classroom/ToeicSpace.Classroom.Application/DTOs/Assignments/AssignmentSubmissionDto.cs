namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentSubmissionDto(Guid Id, int Version, DateTime SubmittedAt, string Status,
    IReadOnlyList<AssignmentFileDto> Files, AssignmentSubmissionGradeDto? Grade = null);
