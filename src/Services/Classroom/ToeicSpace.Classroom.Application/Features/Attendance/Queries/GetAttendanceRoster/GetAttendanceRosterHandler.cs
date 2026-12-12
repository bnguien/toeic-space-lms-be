using ToeicSpace.Classroom.Application.DTOs.Attendance;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;

namespace ToeicSpace.Classroom.Application.Features.Attendance.Queries.GetAttendanceRoster;

public sealed class GetAttendanceRosterHandler(IAttendanceRepository repository)
    : IRequestHandler<GetAttendanceRosterQuery, IReadOnlyList<AttendanceRosterEntryDto>>
{
    public Task<IReadOnlyList<AttendanceRosterEntryDto>> Handle(GetAttendanceRosterQuery request, CancellationToken ct) =>
        repository.ReadRosterAsync(request.Session, request.Actor, request.Role, request.Search, ct);
}
