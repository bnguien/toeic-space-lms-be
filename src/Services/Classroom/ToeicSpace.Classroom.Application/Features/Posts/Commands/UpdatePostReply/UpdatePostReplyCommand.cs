namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReply;

public sealed record UpdatePostReplyCommand(Guid ClassId, PostActor Actor, Guid PostId, Guid ReplyId, string Content) : IRequest<Unit>;
