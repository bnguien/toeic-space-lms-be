using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePostReply;

public sealed record DeletePostReplyCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, Guid ReplyId) : IRequest<Unit>;
