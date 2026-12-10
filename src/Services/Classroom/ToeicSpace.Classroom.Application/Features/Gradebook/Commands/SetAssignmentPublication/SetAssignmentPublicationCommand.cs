namespace ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetAssignmentPublication;

public sealed record SetAssignmentPublicationCommand(
    Guid ClassId,
    Guid AssignmentId,
    Guid Actor,
    string Role,
    bool Published) : IRequest;
