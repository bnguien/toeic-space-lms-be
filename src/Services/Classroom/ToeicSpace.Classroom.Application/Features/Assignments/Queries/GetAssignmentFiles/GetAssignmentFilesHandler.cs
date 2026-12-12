using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFiles;

public sealed class GetAssignmentFilesHandler(AssignmentWorkService work) : IRequestHandler<GetAssignmentFilesQuery, IReadOnlyList<AssignmentFileDto>>
{
    public Task<IReadOnlyList<AssignmentFileDto>> Handle(GetAssignmentFilesQuery request, CancellationToken ct) =>
        work.InstructionsAsync(request.ClassId, request.AssignmentId, request.Actor, request.Staff, request.Admin, ct);
}
