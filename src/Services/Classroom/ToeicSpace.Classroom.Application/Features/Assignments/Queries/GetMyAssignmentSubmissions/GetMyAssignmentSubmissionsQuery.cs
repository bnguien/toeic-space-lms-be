using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyAssignmentSubmissions;

public sealed record GetMyAssignmentSubmissionsQuery(Guid ClassId, Guid AssignmentId, Guid StudentId) : IRequest<AssignmentSubmissionHistoryDto>;
