using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

/// <summary>
/// Reads published class assignments from Classroom's <see cref="IClassAssignmentRepository"/>.
/// Full tests require manual grade publication; practice sets are immediately visible.
/// </summary>
public sealed class ClassroomClassAssignmentSource(IClassAssignmentRepository repository) : IClassAssignmentSource
{
    public async Task<IReadOnlyList<ClassAssignmentRef>> GetAssignmentsAsync(Guid classId, CancellationToken ct)
    {
        var items = await repository.ListAsync(classId, publishedOnly: true, ct);
        return [.. items.Select(a => new ClassAssignmentRef(
            a.Id,
            a.ClassId,
            a.Title,
            a.Kind,
            a.SourceId,
            DateTime.SpecifyKind(a.AvailableFrom, DateTimeKind.Utc),
            a.DueAt is { } due ? DateTime.SpecifyKind(due, DateTimeKind.Utc) : null,
            RequiresPublication: a.Kind == AssignmentKind.Test))];
    }
}
