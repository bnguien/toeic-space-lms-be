using ToeicSpace.Classroom.Application.DTOs.Attendance;

namespace ToeicSpace.Classroom.Application.Features.Attendance.Queries.GetAttendanceAudit;

public sealed record GetAttendanceAuditQuery(Guid Session, Guid Actor, string Role) : IRequest<IReadOnlyList<AttendanceAuditDto>>;
