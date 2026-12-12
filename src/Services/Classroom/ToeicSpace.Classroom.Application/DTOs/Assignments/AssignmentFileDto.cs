namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

public sealed record AssignmentFileDto(Guid Id, string FileName, string ContentType, long SizeBytes);
