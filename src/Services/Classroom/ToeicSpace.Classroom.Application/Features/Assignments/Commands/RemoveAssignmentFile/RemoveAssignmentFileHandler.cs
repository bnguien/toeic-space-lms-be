using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.RemoveAssignmentFile;

public sealed class RemoveAssignmentFileHandler(AssignmentWorkService work) : IRequestHandler<RemoveAssignmentFileCommand>
{
    public Task Handle(RemoveAssignmentFileCommand request, CancellationToken ct) =>
        work.RemoveAsync(request.ClassId, request.AssignmentId, request.FileId, request.Actor, request.Staff, request.Admin, ct);
}
