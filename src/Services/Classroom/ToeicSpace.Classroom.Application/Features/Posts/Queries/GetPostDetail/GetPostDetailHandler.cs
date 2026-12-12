using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostDetail;

public sealed class GetPostDetailHandler(PostAccess access, IPostRepository posts)
    : IRequestHandler<GetPostDetailQuery, PostDto>
{
    public async Task<PostDto> Handle(GetPostDetailQuery r, CancellationToken ct)
    {
        await access.CheckAsync(r.ClassId, r.Actor, ct);
        var result = await posts.ReadAsync(r.ClassId, r.PostId, r.Actor.UserId, 1, 1, ct);
        return result.Items.SingleOrDefault() ?? throw PostRules.Missing();
    }
}
