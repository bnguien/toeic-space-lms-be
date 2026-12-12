using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Attendance;

public sealed record AttendanceAuditDto(
    Guid Id, Guid ClassSessionId, Guid StudentId, AttendanceStatus? PreviousStatus, AttendanceStatus? NewStatus,
    string Action, Guid ModifiedBy, DateTime ModifiedAt, string? Note);
