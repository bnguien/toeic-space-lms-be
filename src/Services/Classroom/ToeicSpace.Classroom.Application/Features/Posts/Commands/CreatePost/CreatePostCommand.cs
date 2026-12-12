using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePost;

public sealed record CreatePostCommand(Guid ClassId, ClassroomActor Actor, string PostType, string? Title, string? Content, Guid[]? AttachmentIds) : IRequest<Guid>;
