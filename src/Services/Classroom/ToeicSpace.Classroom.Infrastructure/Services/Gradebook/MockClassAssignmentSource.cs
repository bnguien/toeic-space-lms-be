using Microsoft.Extensions.Configuration;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

/// <summary>
/// Stand-in for the Class Assignments feature (owned by another team). Reads <c>Gradebook:MockAssignments</c>;
/// an empty or missing section yields no assignments, so production is unaffected unless configured.
/// Replace by registering another <see cref="IClassAssignmentSource"/>; the API and UI do not change.
/// </summary>
public sealed class MockClassAssignmentSource(IConfiguration configuration) : IClassAssignmentSource
{
    public Task<IReadOnlyList<ClassAssignmentRef>> GetAssignmentsAsync(Guid classId, CancellationToken ct)
    {
        var entries = configuration.GetSection("Gradebook:MockAssignments").Get<List<MockClassAssignmentEntry>>() ?? [];
        IReadOnlyList<ClassAssignmentRef> result = [.. entries
            .Where(e => e.Id != Guid.Empty && e.SourceId != Guid.Empty && (e.ClassId is null || e.ClassId == classId))
            .OrderBy(e => e.DueAt ?? DateTime.MaxValue).ThenBy(e => e.Title)
            .Select(e => new ClassAssignmentRef(e.Id, classId, e.Title, e.Kind, e.SourceId,
                DateTime.SpecifyKind(e.AvailableFrom, DateTimeKind.Utc),
                e.DueAt is { } due ? DateTime.SpecifyKind(due, DateTimeKind.Utc) : null, e.RequiresPublication))];
        return Task.FromResult(result);
    }
}
