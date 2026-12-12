namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePostReply;

public sealed record DeletePostReplyCommand(Guid ClassId, PostActor Actor, Guid PostId, Guid ReplyId) : IRequest<Unit>;
