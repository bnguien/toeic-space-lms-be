using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IClassAssignmentRepository
{
    Task<ClassAssignment?> GetAsync(Guid classId, Guid assignmentId, bool tracking, CancellationToken ct);

    /// <summary>Ordered by due date (open-ended last), then available date.</summary>
    Task<IReadOnlyList<ClassAssignment>> ListAsync(Guid classId, bool publishedOnly, CancellationToken ct);

    /// <summary>Practice sets already assigned to this class, including drafts.</summary>
    Task<IReadOnlyList<Guid>> ListUsedPracticeSetIdsAsync(Guid classId, CancellationToken ct);

    Task<ClassAssignment?> FindByIdAsync(Guid assignmentId, CancellationToken ct);

    void Add(ClassAssignment assignment);
    void Remove(ClassAssignment assignment);
}
