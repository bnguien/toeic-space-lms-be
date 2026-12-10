using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookClassInfo(
    Guid ClassId,
    string Code,
    string Name,
    ClassStatus Status,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string? TeacherName);
