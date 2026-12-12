using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookAssignmentDto(
    Guid Id,
    string Title,
    AssignmentKind Kind,
    DateTime? DueAt,
    bool RequiresPublication,
    bool IsPublished,
    int CompletedCount,
    int OverdueCount,
    double? AveragePercent, decimal? MaxScore = null);
