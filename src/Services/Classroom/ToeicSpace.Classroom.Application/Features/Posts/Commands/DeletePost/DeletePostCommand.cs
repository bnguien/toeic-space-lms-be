namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePost;

public sealed record DeletePostCommand(Guid ClassId, PostActor Actor, Guid PostId) : IRequest<Unit>;
