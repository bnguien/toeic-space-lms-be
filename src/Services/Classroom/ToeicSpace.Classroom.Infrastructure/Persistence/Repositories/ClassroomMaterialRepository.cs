using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class ClassroomMaterialRepository(ClassroomDbContext db) : IClassroomMaterialRepository
{
    public Task<bool> ClassExistsAsync(Guid classId, CancellationToken ct) =>
        db.Classes.AnyAsync(x => x.Id == classId, ct);

    public Task<bool> IsAssignedTeacherAsync(Guid classId, Guid teacherId, CancellationToken ct) =>
        db.ClassInstructors.AnyAsync(x =>
            x.ClassId == classId && x.TeacherId == teacherId && x.UnassignedAt == null, ct);

    public Task<bool> IsActiveStudentAsync(Guid classId, Guid studentId, CancellationToken ct) =>
        db.ClassEnrollments.AnyAsync(x =>
            x.ClassId == classId && x.StudentId == studentId &&
            x.Status == EnrollmentStatus.Active && x.WithdrawnAt == null, ct);

    public Task<bool> SessionBelongsToClassAsync(Guid classId, Guid sessionId, CancellationToken ct) =>
        db.ClassSessions.AnyAsync(x => x.Id == sessionId && x.ClassId == classId, ct);

    public async Task<IReadOnlyList<ClassroomMaterial>> ListAsync(
        Guid classId, Guid? sessionId, bool publishedOnly, CancellationToken ct)
    {
        var query = db.ClassroomMaterials.AsNoTracking().Where(x => x.ClassId == classId);
        if (sessionId.HasValue)
            query = query.Where(x => x.ClassSessionId == null || x.ClassSessionId == sessionId);
        if (publishedOnly)
            query = query.Where(x => x.Status == "Published");
        return await query.OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    }

    public Task<ClassroomMaterial?> GetAsync(Guid classId, Guid id, CancellationToken ct) =>
        db.ClassroomMaterials.FirstOrDefaultAsync(x => x.Id == id && x.ClassId == classId, ct);

    public void Add(ClassroomMaterial material) => db.ClassroomMaterials.Add(material);

    public void Remove(ClassroomMaterial material) => db.ClassroomMaterials.Remove(material);
}
