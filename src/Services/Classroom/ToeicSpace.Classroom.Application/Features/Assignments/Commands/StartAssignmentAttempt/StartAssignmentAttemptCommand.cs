namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.StartAssignmentAttempt;

public sealed record StartAssignmentAttemptCommand(Guid StudentId, Guid ClassId, Guid AssignmentId) : IRequest<Guid>;
