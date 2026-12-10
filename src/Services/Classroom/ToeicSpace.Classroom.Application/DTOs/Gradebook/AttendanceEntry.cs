using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record AttendanceEntry(
    Guid SessionId,
    string Title,
    DateTime StartAt,
    AttendanceStatus Status,
    string? Note);
