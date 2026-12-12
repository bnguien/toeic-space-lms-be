using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IGradebookDataReader
{
    Task<GradebookClassInfo?> GetClassAsync(Guid classId, CancellationToken ct);
    Task<IReadOnlyList<GradebookClassInfo>> ListClassesAsync(string? search, ClassStatus? status, int limit, CancellationToken ct);
    Task<bool> IsCurrentInstructorAsync(Guid classId, Guid teacherId, CancellationToken ct);
    Task<bool> HasEnrollmentAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<IReadOnlyList<GradebookStudent>> GetRosterAsync(Guid classId, CancellationToken ct);
    Task<GradebookStudent?> GetStudentAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, AttendanceCounts>> GetAttendanceAsync(Guid classId, CancellationToken ct);
    Task<IReadOnlyList<AttendanceEntry>> GetAttendanceHistoryAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<IReadOnlyList<FileGradebookEntry>> GetFileResultsAsync(Guid classId, Guid[] assignmentIds, Guid[] studentIds,
        CancellationToken ct);
    Task<IReadOnlySet<Guid>> GetPublishedAssignmentIdsAsync(Guid classId, CancellationToken ct);
}
