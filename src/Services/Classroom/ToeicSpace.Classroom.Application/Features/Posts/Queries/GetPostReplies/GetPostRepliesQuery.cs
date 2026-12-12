using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Common.Pagination;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostReplies;

public sealed record GetPostRepliesQuery(Guid ClassId, ClassroomActor Actor, Guid PostId, int Page, int PageSize) : IRequest<PagedResult<PostReplyDto>>;
