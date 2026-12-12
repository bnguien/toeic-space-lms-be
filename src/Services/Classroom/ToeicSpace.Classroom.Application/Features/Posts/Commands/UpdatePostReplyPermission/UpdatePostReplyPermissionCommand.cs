namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReplyPermission;

public sealed record UpdatePostReplyPermissionCommand(Guid ClassId, PostActor Actor, Guid PostId, bool AllowReplies) : IRequest<Unit>;
