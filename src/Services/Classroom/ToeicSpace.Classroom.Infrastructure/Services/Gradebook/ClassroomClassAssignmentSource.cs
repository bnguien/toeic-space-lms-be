using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

/// <summary>
/// Reads published class assignments from Classroom's <see cref="IClassAssignmentRepository"/>.
/// Full tests and file assignments require grade publication; practice sets are immediately visible.
/// </summary>
public sealed class ClassroomClassAssignmentSource(IClassAssignmentRepository repository) : IClassAssignmentSource
{
    public async Task<IReadOnlyList<ClassAssignmentRef>> GetAssignmentsAsync(Guid classId, CancellationToken ct)
    {
        var items = await repository.ListAsync(classId, publishedOnly: true, ct);
        return [.. items.Select(a => a.ToGradebookRef())];
    }
}
