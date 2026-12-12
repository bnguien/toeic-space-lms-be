using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentStudentSubmissions;

public sealed class GetAssignmentStudentSubmissionsHandler(AssignmentWorkService work) : IRequestHandler<GetAssignmentStudentSubmissionsQuery, IReadOnlyList<AssignmentSubmissionDto>>
{
    public Task<IReadOnlyList<AssignmentSubmissionDto>> Handle(GetAssignmentStudentSubmissionsQuery request, CancellationToken ct) =>
        work.StaffHistoryAsync(request.ClassId, request.AssignmentId, request.StudentId, request.Actor, request.Admin, ct);
}
