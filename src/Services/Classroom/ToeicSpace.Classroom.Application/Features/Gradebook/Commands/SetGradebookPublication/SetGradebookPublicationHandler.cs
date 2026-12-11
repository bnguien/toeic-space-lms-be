using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetGradebookPublication;

public sealed class SetGradebookPublicationHandler(
    IGradebookDataReader reader,
    IGradebookPublicationRepository publications,
    IClassAssignmentSource assignmentSource) : IRequestHandler<SetGradebookPublicationCommand>
{
    public async Task Handle(SetGradebookPublicationCommand request, CancellationToken ct)
    {
        await GradebookSnapshotLoader.AuthorizeStaffAsync(reader, request.ClassId, request.Actor, request.Role, ct);
        var assignment = (await assignmentSource.GetAssignmentsAsync(request.ClassId, ct))
            .FirstOrDefault(a => a.AssignmentId == request.AssignmentId)
            ?? throw new ClassRuleException("assignment_not_found", "Assignment not found.", 404);
        if (!assignment.RequiresPublication)
            throw new ClassRuleException("publication_not_required", "This assignment is always visible to students.", 409);
        await publications.SetPublicationAsync(request.ClassId, request.AssignmentId, assignment.Title, request.Actor, request.Published, ct);
    }
}
