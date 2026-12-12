using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentSubmissionRoster;

public sealed class GetAssignmentSubmissionRosterHandler(AssignmentWorkService work) : IRequestHandler<GetAssignmentSubmissionRosterQuery, PagedResult<AssignmentSubmissionRosterRow>>
{
    public Task<PagedResult<AssignmentSubmissionRosterRow>> Handle(GetAssignmentSubmissionRosterQuery request, CancellationToken ct) =>
        work.RosterAsync(request.ClassId, request.AssignmentId, request.Actor, request.Admin, request.Page, request.PageSize, ct);
}
