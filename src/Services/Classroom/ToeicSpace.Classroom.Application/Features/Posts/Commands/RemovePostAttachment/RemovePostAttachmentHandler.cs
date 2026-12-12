using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostAttachment;

public sealed class RemovePostAttachmentHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<RemovePostAttachmentCommand, Unit>
{
    public async Task<Unit> Handle(RemovePostAttachmentCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        var files = await posts.FilesAsync(post.Id, ct);
        var file = files.SingleOrDefault(x => x.Id == r.AttachmentId && x.ClassId == r.ClassId)
            ?? throw PostRules.Missing();
        PostRules.RequireAuthor(post, r.Actor);
        PostRules.RequireBody(post.Content, files.Count - 1);
        file.Status = "Removed";
        post.UpdatedAt = DateTime.UtcNow;
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
