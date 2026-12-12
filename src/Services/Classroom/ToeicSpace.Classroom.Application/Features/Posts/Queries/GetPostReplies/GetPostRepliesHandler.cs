using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostReplies;

public sealed class GetPostRepliesHandler(PostAccess access, IPostRepository posts)
    : IRequestHandler<GetPostRepliesQuery, PagedResult<PostReplyDto>>
{
    public async Task<PagedResult<PostReplyDto>> Handle(GetPostRepliesQuery r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        return await posts.RepliesAsync(post.Id, r.Page, r.PageSize, ct);
    }
}
