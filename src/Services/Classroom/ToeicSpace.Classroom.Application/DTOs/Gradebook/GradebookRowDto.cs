namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookRowDto(
    Guid StudentId,
    string Name,
    string Email,
    int Assigned,
    int Completed,
    int Overdue,
    double CompletionRate,
    double? AveragePercent,
    double? AttendanceRate,
    int AttendanceRecorded,
    IReadOnlyList<GradebookCellDto> Cells);
