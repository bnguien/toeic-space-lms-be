using ToeicSpace.Classroom.Application.DTOs.Attendance;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;

namespace ToeicSpace.Classroom.Application.Features.Attendance.Queries.GetAttendance;

public sealed class GetAttendanceHandler(IAttendanceRepository repository) : IRequestHandler<GetAttendanceQuery, IReadOnlyList<AttendanceRecordDto>>
{
    public Task<IReadOnlyList<AttendanceRecordDto>> Handle(GetAttendanceQuery request, CancellationToken ct) =>
        repository.ReadRecordsAsync(request.Session, request.Actor, request.Role, ct);
}
