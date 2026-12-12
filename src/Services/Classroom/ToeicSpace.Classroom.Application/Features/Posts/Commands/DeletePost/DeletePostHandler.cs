using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePost;

public sealed class DeletePostHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<DeletePostCommand, Unit>
{
    public async Task<Unit> Handle(DeletePostCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        if (!r.Actor.IsStaff) PostRules.RequireAuthor(post, r.Actor);
        post.DeletedAt = DateTime.UtcNow;
        foreach (var file in await posts.FilesAsync(post.Id, ct)) file.Status = "Removed";
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
