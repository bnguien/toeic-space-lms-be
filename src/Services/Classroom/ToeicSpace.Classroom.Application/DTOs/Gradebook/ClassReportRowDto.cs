using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record ClassReportRowDto(
    Guid ClassId,
    string Code,
    string Name,
    ClassStatus Status,
    string? TeacherName,
    int StudentCount,
    int AssignmentCount,
    double? AveragePercent,
    double CompletionRate,
    int OverdueCount,
    double? AttendanceRate);
