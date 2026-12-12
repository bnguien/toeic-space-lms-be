using ToeicSpace.Classroom.Application.Interfaces;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.SetPostPin;

public sealed class SetPostPinHandler(PostAccess access, IUnitOfWork unit)
    : IRequestHandler<SetPostPinCommand, Unit>
{
    public async Task<Unit> Handle(SetPostPinCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        if (!r.Actor.Staff) throw PostRules.Forbidden();
        if (post.IsPinned == r.IsPinned) return Unit.Value;
        post.IsPinned = r.IsPinned;
        post.PinnedAt = r.IsPinned ? DateTime.UtcNow : null;
        post.PinnedBy = r.IsPinned ? r.Actor.UserId : null;
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
