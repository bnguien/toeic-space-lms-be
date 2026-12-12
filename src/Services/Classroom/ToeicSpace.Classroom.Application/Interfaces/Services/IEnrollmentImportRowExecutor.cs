using ToeicSpace.Classroom.Application.DTOs.Enrollments;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

public interface IEnrollmentImportRowExecutor
{
    Task<ImportStudentRowResult> ExecuteAsync(
        Guid classId, Guid adminId, EnrollmentImportRow row, bool notifyTeacher, CancellationToken ct);
}
