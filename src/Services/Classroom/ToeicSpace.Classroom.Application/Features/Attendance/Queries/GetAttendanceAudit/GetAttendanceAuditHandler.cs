using ToeicSpace.Classroom.Application.DTOs.Attendance;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;

namespace ToeicSpace.Classroom.Application.Features.Attendance.Queries.GetAttendanceAudit;

public sealed class GetAttendanceAuditHandler(IAttendanceRepository repository)
    : IRequestHandler<GetAttendanceAuditQuery, IReadOnlyList<AttendanceAuditDto>>
{
    public Task<IReadOnlyList<AttendanceAuditDto>> Handle(GetAttendanceAuditQuery request, CancellationToken ct) =>
        repository.ReadAuditAsync(request.Session, request.Actor, request.Role, ct);
}
