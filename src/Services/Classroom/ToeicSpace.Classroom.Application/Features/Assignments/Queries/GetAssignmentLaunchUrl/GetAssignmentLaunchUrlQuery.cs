using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;

public sealed record GetAssignmentLaunchUrlQuery(Guid StudentId, Guid ClassId, Guid AssignmentId) : IRequest<AssignmentLaunchDto>;
