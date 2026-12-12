using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePost;

public sealed class UpdatePostHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<UpdatePostCommand, Unit>
{
    public async Task<Unit> Handle(UpdatePostCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        PostRules.RequireAuthor(post, r.Actor);
        if (string.IsNullOrWhiteSpace(r.Content))
            PostRules.RequireBody(r.Content, (await posts.FilesAsync(post.Id, ct)).Count);
        post.Title = r.Title?.Trim();
        post.Content = r.Content?.Trim() ?? string.Empty;
        post.UpdatedAt = DateTime.UtcNow;
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
