using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePostReply;

public sealed record CreatePostReplyCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, string Content) : IRequest<Guid>;
