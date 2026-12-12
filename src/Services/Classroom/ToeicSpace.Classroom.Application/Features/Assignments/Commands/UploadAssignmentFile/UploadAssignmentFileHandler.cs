using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.UploadAssignmentFile;

public sealed class UploadAssignmentFileHandler(AssignmentWorkService work) : IRequestHandler<UploadAssignmentFileCommand, AssignmentFileDto>
{
    public Task<AssignmentFileDto> Handle(UploadAssignmentFileCommand request, CancellationToken ct) =>
        work.UploadAsync(request.ClassId, request.AssignmentId, request.Actor, request.Staff, request.Admin,
            request.FileName, request.ContentType, request.Size, request.Content, ct);
}
