namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookSummaryDto(
    int StudentCount,
    int AssignmentCount,
    double? AveragePercent,
    double CompletionRate,
    int OverdueCount,
    double? AttendanceRate);
