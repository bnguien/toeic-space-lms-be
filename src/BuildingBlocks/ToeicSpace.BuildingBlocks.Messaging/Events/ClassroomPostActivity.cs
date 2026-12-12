namespace ToeicSpace.BuildingBlocks.Messaging.Events;

public sealed record ClassroomPostActivity(Guid ClassId, string ClassName, Guid PostId, string PostType,
    Guid? AuthorId, string? AuthorName, string? Title, Guid? ReferenceId, string? ResourceKind,
    Guid? ReplyId = null, Guid? ReplyAuthorId = null, string? RecipientRole = null);
