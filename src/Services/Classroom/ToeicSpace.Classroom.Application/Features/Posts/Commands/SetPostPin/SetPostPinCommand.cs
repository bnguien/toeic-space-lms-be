namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.SetPostPin;

public sealed record SetPostPinCommand(Guid ClassId, PostActor Actor, Guid PostId, bool IsPinned) : IRequest<Unit>;
