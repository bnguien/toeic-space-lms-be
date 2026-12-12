namespace ToeicSpace.Assessment.Application.DTOs.Gradebook;

public sealed record GradebookSourceRef(GradebookSourceKind Kind, Guid Id, Guid AssignmentId);
