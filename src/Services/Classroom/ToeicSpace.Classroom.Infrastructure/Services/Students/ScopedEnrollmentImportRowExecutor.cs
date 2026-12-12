using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Classroom.Application.DTOs.Enrollments;
using ToeicSpace.Classroom.Application.Features.Enrollments.Commands.ImportStudents;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Infrastructure.Services.Students;

public sealed class ScopedEnrollmentImportRowExecutor(IServiceScopeFactory scopes) : IEnrollmentImportRowExecutor
{
    public async Task<ImportStudentRowResult> ExecuteAsync(
        Guid classId, Guid adminId, EnrollmentImportRow row, bool notifyTeacher, CancellationToken ct)
    {
        // A failed save can leave tracked changes behind, so each row owns its scope.
        await using var scope = scopes.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<EnrollmentImportRowProcessor>();
        return await processor.ProcessAsync(classId, adminId, row, notifyTeacher, ct);
    }
}
