using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IClassroomMaterialRepository
{
    Task<bool> ClassExistsAsync(Guid classId, CancellationToken ct);
    Task<bool> IsAssignedTeacherAsync(Guid classId, Guid teacherId, CancellationToken ct);
    Task<bool> IsActiveStudentAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<bool> SessionBelongsToClassAsync(Guid classId, Guid sessionId, CancellationToken ct);
    Task<IReadOnlyList<ClassroomMaterial>> ListAsync(
        Guid classId, Guid? sessionId, bool publishedOnly, CancellationToken ct);
    Task<ClassroomMaterial?> GetAsync(Guid classId, Guid id, CancellationToken ct);
    void Add(ClassroomMaterial material);
    void Remove(ClassroomMaterial material);
}
