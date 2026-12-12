using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.API.Contracts.Attendance;

public sealed record Entry(AttendanceStatus Status, string? Note);
