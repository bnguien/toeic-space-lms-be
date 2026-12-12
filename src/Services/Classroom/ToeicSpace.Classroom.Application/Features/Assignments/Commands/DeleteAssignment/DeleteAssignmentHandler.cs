using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.DeleteAssignment;

/// <summary>Removes the assignment only; attempts stay in Assessment as the student's own practice history.</summary>
public sealed class DeleteAssignmentHandler(
    ClassAccessService access,
    IClassAssignmentRepository assignments,
    IAssignmentWorkRepository work,
    IUnitOfWork unitOfWork,
    ILogger<DeleteAssignmentHandler> logger) : IRequestHandler<DeleteAssignmentCommand>
{
    public async Task Handle(DeleteAssignmentCommand request, CancellationToken ct)
    {
        await access.EnsureEditableAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var entity = await assignments.GetAsync(request.ClassId, request.AssignmentId, true, ct)
            ?? throw ClassRuleException.AssignmentNotFound();
        if (entity.Kind == ToeicSpace.Classroom.Domain.Enums.AssignmentKind.FileAssignment &&
            await work.HasSubmissionsAsync(entity.Id, ct))
            throw new ClassRuleException("assignment_has_submissions", "An assignment with submitted work cannot be deleted.", 409);
        assignments.Remove(entity);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Assignment {AssignmentId} deleted by {ActorId}", entity.Id, request.ActorId);
    }
}
