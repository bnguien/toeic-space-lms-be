using System.Text.Json.Serialization;

namespace ToeicSpace.Classroom.API.DTOs;

public sealed record CreatePostRequest(string PostType, string? Title, string? Content, Guid[]? AttachmentIds);
public sealed record UpdatePostRequest(string? Title, string? Content);
public sealed record PostPinRequest([property: JsonRequired] bool IsPinned);
public sealed record PostPermissionRequest([property: JsonRequired] bool AllowReplies);
public sealed record PostReplyRequest(string Content);
