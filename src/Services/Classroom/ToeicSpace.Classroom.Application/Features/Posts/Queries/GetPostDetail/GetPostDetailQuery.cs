using ToeicSpace.Classroom.Application.DTOs.Posts;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostDetail;

public sealed record GetPostDetailQuery(Guid ClassId, PostActor Actor, Guid PostId) : IRequest<PostDto>;
