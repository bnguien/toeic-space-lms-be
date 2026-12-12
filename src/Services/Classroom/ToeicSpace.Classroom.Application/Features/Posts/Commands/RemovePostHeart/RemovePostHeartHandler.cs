using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostHeart;

public sealed class RemovePostHeartHandler(PostAccess access, IPostRepository posts)
    : IRequestHandler<RemovePostHeartCommand, PostHeartDto>
{
    public async Task<PostHeartDto> Handle(RemovePostHeartCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        return await posts.SetHeartAsync(r.ClassId, post.Id, r.Actor.UserId, false, ct);
    }
}
