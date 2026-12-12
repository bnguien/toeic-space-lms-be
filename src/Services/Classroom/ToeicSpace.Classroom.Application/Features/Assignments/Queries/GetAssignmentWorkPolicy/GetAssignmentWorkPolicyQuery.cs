namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentWorkPolicy;

public sealed record GetAssignmentWorkPolicyQuery(Guid AssignmentId) : IRequest<AssignmentWorkPolicyDto>;

public sealed record AssignmentWorkPolicyDto(DateTime? CloseAt, bool IsOpen);
