using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetAssignmentPublication;

public sealed class SetAssignmentPublicationHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource) : IRequestHandler<SetAssignmentPublicationCommand>
{
    public async Task Handle(SetAssignmentPublicationCommand request, CancellationToken ct)
    {
        await GradebookSnapshotLoader.AuthorizeStaffAsync(reader, request.ClassId, request.Actor, request.Role, ct);
        var assignment = (await assignmentSource.GetAssignmentsAsync(request.ClassId, ct))
            .FirstOrDefault(a => a.AssignmentId == request.AssignmentId)
            ?? throw new ClassRuleException("assignment_not_found", "Assignment not found.", 404);
        if (!assignment.RequiresPublication)
            throw new ClassRuleException("publication_not_required", "This assignment is always visible to students.", 409);
        await reader.SetPublicationAsync(request.ClassId, request.AssignmentId, assignment.Title, request.Actor, request.Published, ct);
    }
}
