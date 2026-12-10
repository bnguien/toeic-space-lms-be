namespace ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetGradebookPublication;

public sealed record SetGradebookPublicationCommand(
    Guid ClassId,
    Guid AssignmentId,
    Guid Actor,
    string Role,
    bool Published) : IRequest;
