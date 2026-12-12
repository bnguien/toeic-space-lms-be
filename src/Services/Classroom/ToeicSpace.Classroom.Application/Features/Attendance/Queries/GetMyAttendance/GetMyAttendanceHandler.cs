using ToeicSpace.Classroom.Application.DTOs.Attendance;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;

namespace ToeicSpace.Classroom.Application.Features.Attendance.Queries.GetMyAttendance;

public sealed class GetMyAttendanceHandler(IAttendanceRepository repository)
    : IRequestHandler<GetMyAttendanceQuery, IReadOnlyList<AttendanceRecordDto>>
{
    public Task<IReadOnlyList<AttendanceRecordDto>> Handle(GetMyAttendanceQuery request, CancellationToken ct) =>
        repository.HistoryAsync(request.Student, ct);
}
