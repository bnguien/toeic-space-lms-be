using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Attendance;

public sealed record AttendanceRecordDto(
    Guid Id, Guid ClassSessionId, Guid StudentId, AttendanceStatus Status, string? Note,
    Guid RecordedBy, DateTime RecordedAt, DateTime UpdatedAt);
