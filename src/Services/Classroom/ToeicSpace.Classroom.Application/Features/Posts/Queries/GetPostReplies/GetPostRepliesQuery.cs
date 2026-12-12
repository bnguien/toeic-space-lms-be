using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Common.Pagination;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostReplies;

public sealed record GetPostRepliesQuery(Guid ClassId, PostActor Actor, Guid PostId, int Page, int PageSize) : IRequest<PagedResult<PostReplyDto>>;
