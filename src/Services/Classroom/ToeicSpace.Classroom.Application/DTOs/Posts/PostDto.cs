namespace ToeicSpace.Classroom.Application.DTOs.Posts;

public sealed record PostDto(Guid Id, Guid ClassId, string PostType, Guid? AuthorId,
    string AuthorName, string? AvatarUrl, string? Title, string Content, DateTime CreatedAt,
    DateTime UpdatedAt, bool IsPinned, DateTime? PinnedAt, bool AllowReplies, Guid? ReferenceId,
    int ReplyCount, int HeartCount, bool IsHeartedByMe, IReadOnlyList<PostFileDto> Attachments)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PostResourceDto? Resource { get; init; }
}

public sealed record PostResourceDto(string Kind, Guid? ClassSessionId = null, DateTime? AvailableFrom = null,
    DateTime? DueAt = null, DateTime? CloseAt = null);

public sealed record PostFileDto(Guid Id, string FileName, string ContentType, long SizeBytes);
public sealed record PostReplyDto(Guid Id, Guid PostId, Guid AuthorId, string AuthorName,
    string? AvatarUrl, string Content, DateTime CreatedAt, DateTime UpdatedAt);
public sealed record PostHeartDto(Guid PostId, int HeartCount, bool IsHeartedByMe);
