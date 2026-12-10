using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class ClassAssignmentRepository(ClassroomDbContext db) : IClassAssignmentRepository
{
    public Task<ClassAssignment?> GetAsync(Guid classId, Guid assignmentId, bool tracking, CancellationToken ct) =>
        PersistenceExceptionTranslator.ExecuteAsync(() =>
        {
            var query = tracking ? db.ClassAssignments : db.ClassAssignments.AsNoTracking();
            return query.FirstOrDefaultAsync(x => x.Id == assignmentId && x.ClassId == classId, ct);
        });

    public Task<IReadOnlyList<ClassAssignment>> ListAsync(Guid classId, bool publishedOnly, CancellationToken ct) =>
        PersistenceExceptionTranslator.ExecuteAsync<IReadOnlyList<ClassAssignment>>(async () =>
        {
            var query = db.ClassAssignments.AsNoTracking().Where(x => x.ClassId == classId);
            if (publishedOnly) query = query.Where(x => x.Status == AssignmentStatus.Published);
            return await query
                .OrderBy(x => x.DueAt == null).ThenBy(x => x.DueAt).ThenBy(x => x.AvailableFrom).ThenBy(x => x.Id)
                .ToListAsync(ct);
        });

    public void Add(ClassAssignment assignment) => db.ClassAssignments.Add(assignment);

    public void Remove(ClassAssignment assignment) => db.ClassAssignments.Remove(assignment);
}
