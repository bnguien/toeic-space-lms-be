using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyAssignmentSubmissions;

public sealed class GetMyAssignmentSubmissionsHandler(AssignmentWorkService work) : IRequestHandler<GetMyAssignmentSubmissionsQuery, AssignmentSubmissionHistoryDto>
{
    public Task<AssignmentSubmissionHistoryDto> Handle(GetMyAssignmentSubmissionsQuery request, CancellationToken ct) =>
        work.MyHistoryAsync(request.ClassId, request.AssignmentId, request.StudentId, ct);
}
