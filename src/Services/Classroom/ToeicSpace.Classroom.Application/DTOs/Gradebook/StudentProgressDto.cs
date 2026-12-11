namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record StudentProgressDto(
    GradebookClassInfo Class,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    GradebookRowDto Summary,
    IReadOnlyList<GradebookAssignmentDto> Assignments,
    IReadOnlyList<AttemptHistoryItemDto> History,
    IReadOnlyList<TrendPointDto> Trend,
    AttendanceSummaryDto Attendance);
