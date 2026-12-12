namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePost;

public sealed record CreatePostCommand(Guid ClassId, PostActor Actor, string PostType, string? Title, string? Content, Guid[]? AttachmentIds) : IRequest<Guid>;
