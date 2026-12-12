using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Common.Pagination;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetClassPosts;

public sealed record GetClassPostsQuery(Guid ClassId, ClassroomActor Actor, int Page, int PageSize) : IRequest<PagedResult<PostDto>>;
