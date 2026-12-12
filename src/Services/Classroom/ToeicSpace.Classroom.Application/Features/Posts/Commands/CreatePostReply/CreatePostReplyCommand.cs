namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePostReply;

public sealed record CreatePostReplyCommand(Guid ClassId, PostActor Actor, Guid PostId, string Content) : IRequest<Guid>;
