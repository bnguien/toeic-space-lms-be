using ToeicSpace.Classroom.Application.DTOs.Attendance;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IAttendanceRepository
{
    Task<IReadOnlyList<AttendanceRecordDto>> ReadRecordsAsync(Guid session, Guid actor, string role, CancellationToken ct);
    Task<IReadOnlyList<AttendanceRosterEntryDto>> ReadRosterAsync(Guid session, Guid actor, string role, string? search, CancellationToken ct);
    Task<IReadOnlyList<AttendanceAuditDto>> ReadAuditAsync(Guid session, Guid actor, string role, CancellationToken ct);

    Task WriteAsync(Guid session, Guid actor, string role, IReadOnlyList<AttendanceInputDto> items, Guid? remove,
        CancellationToken ct);

    Task<IReadOnlyList<AttendanceRecordDto>> HistoryAsync(Guid student, CancellationToken ct);
}