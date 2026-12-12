using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DiscardPostAttachment;

public sealed class DiscardPostAttachmentHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<DiscardPostAttachmentCommand, Unit>
{
    public async Task<Unit> Handle(DiscardPostAttachmentCommand r, CancellationToken ct)
    {
        await access.CheckAsync(r.ClassId, r.Actor, ct);
        var files = await posts.PendingAsync(r.ClassId, r.Actor.UserId, [r.AttachmentId], ct);
        var file = files.SingleOrDefault() ?? throw PostRules.Missing();
        file.Status = "Removed";
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
