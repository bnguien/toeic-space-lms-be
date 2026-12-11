namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record AttendanceSummaryDto(
    int Present,
    int Late,
    int Absent,
    int Excused,
    int Recorded,
    double? Rate,
    IReadOnlyList<AttendanceEntry> History);
