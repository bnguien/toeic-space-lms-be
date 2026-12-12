namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePost;

public sealed record UpdatePostCommand(Guid ClassId, PostActor Actor, Guid PostId, string? Title, string? Content) : IRequest<Unit>;
