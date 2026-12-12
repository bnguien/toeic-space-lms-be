using ToeicSpace.Classroom.Application.DTOs.Posts;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.AddPostHeart;

public sealed record AddPostHeartCommand(Guid ClassId, PostActor Actor, Guid PostId) : IRequest<PostHeartDto>;
