namespace ToeicSpace.Classroom.Application.DTOs.Posts;

public enum PostChangeKind
{
    PostCreated, PostUpdated, PostDeleted, PostVisibilityChanged, PostPinnedChanged,
    PostReplyPermissionChanged, PostHeartChanged, PostReplyCreated, PostReplyUpdated, PostReplyDeleted
}

public sealed record PostChange(Guid EventId, Guid ClassId, Guid PostId, Guid? ReplyId, DateTime OccurredAt);
