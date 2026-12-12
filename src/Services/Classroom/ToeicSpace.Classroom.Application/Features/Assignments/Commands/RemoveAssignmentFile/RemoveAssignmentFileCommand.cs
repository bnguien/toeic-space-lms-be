namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.RemoveAssignmentFile;

public sealed record RemoveAssignmentFileCommand(Guid ClassId, Guid AssignmentId, Guid FileId, Guid Actor, bool Staff, bool Admin) : IRequest;
