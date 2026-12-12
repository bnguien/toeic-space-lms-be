using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookSourceRef(AssignmentKind Kind, Guid Id, Guid AssignmentId);
