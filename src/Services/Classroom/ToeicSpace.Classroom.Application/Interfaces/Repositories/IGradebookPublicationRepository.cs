namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IGradebookPublicationRepository
{
    Task SetPublicationAsync(Guid classId, Guid assignmentId, string assignmentTitle, Guid actorId, bool published, CancellationToken ct);
}
