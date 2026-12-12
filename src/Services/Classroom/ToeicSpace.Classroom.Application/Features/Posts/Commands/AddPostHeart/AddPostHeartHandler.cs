using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.AddPostHeart;

public sealed class AddPostHeartHandler(PostAccess access, IPostRepository posts)
    : IRequestHandler<AddPostHeartCommand, PostHeartDto>
{
    public async Task<PostHeartDto> Handle(AddPostHeartCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        return await posts.SetHeartAsync(r.ClassId, post.Id, r.Actor.UserId, true, ct);
    }
}
