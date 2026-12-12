using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReply;

public sealed record UpdatePostReplyCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, Guid ReplyId, string Content) : IRequest<Unit>;
