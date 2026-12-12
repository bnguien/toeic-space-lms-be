using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Common.Pagination;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentSubmissionRoster;

public sealed record GetAssignmentSubmissionRosterQuery(Guid ClassId, Guid AssignmentId, Guid Actor, bool Admin, int Page, int PageSize) : IRequest<PagedResult<AssignmentSubmissionRosterRow>>;
