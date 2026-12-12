using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReplyPermission;

public sealed record UpdatePostReplyPermissionCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, bool AllowReplies) : IRequest<Unit>;
