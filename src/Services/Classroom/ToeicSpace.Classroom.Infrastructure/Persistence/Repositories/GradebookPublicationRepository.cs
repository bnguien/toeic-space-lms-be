using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class GradebookPublicationRepository(
    ClassroomDbContext db,
    TimeProvider clock) : IGradebookPublicationRepository
{
    public async Task SetPublicationAsync(
        Guid classId, Guid assignmentId, string assignmentTitle, Guid actorId, bool published, CancellationToken ct)
    {
        var existing = await db.GradebookPublications
            .SingleOrDefaultAsync(x => x.ClassId == classId && x.AssignmentId == assignmentId, ct);
        if (published && existing is null)
            db.GradebookPublications.Add(new()
            {
                ClassId = classId,
                AssignmentId = assignmentId,
                PublishedBy = actorId,
                PublishedAt = clock.GetUtcNow().UtcDateTime,
                AssignmentTitle = assignmentTitle
            });
        else if (!published && existing is not null)
        {
            existing.AssignmentTitle = assignmentTitle;
            db.GradebookPublications.Remove(existing);
        }
        else
            return;
        var assignment = await db.ClassAssignments.SingleOrDefaultAsync(x => x.Id == assignmentId && x.ClassId == classId, ct);
        if (assignment is not null) assignment.Revision = Guid.NewGuid();
        await PersistenceExceptionTranslator.ExecuteAsync(() => db.SaveChangesAsync(ct));
    }
}
