namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.DeleteAssignment;

public sealed record DeleteAssignmentCommand(Guid ClassId, Guid AssignmentId, Guid ActorId, bool IsAdmin) : IRequest;
