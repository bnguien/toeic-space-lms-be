using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentAttemptStatus;

public sealed record GetAssignmentAttemptStatusQuery(Guid StudentId, Guid ClassId, Guid AssignmentId)
    : IRequest<AssignmentAttemptStatusDto>;
