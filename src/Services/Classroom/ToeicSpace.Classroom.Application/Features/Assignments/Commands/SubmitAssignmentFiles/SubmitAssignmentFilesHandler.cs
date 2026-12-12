using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.SubmitAssignmentFiles;

public sealed class SubmitAssignmentFilesHandler(AssignmentWorkService work) : IRequestHandler<SubmitAssignmentFilesCommand, AssignmentSubmissionDto>
{
    public Task<AssignmentSubmissionDto> Handle(SubmitAssignmentFilesCommand request, CancellationToken ct) =>
        work.SubmitAsync(request.ClassId, request.AssignmentId, request.StudentId, request.RequestId, request.FileIds, ct);
}
