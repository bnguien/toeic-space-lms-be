namespace ToeicSpace.Classroom.API.Contracts.Posts;

public sealed record CreatePostRequest(string PostType, string? Title, string? Content, Guid[]? AttachmentIds);
