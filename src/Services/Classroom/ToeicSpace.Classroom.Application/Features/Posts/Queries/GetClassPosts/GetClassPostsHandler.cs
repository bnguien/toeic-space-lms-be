using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetClassPosts;

public sealed class GetClassPostsHandler(PostAccess access, IPostRepository posts)
    : IRequestHandler<GetClassPostsQuery, PagedResult<PostDto>>
{
    public async Task<PagedResult<PostDto>> Handle(GetClassPostsQuery r, CancellationToken ct)
    {
        await access.CheckAsync(r.ClassId, r.Actor, ct);
        return await posts.ReadAsync(r.ClassId, null, r.Actor.UserId, r.Page, r.PageSize, ct);
    }
}
