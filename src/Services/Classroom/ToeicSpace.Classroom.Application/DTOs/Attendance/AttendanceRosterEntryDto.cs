namespace ToeicSpace.Classroom.Application.DTOs.Attendance;

public sealed record AttendanceRosterEntryDto(
    Guid StudentId, string Name, string Email, string Status, AttendanceRecordDto? Record);
