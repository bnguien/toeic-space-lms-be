using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReplyPermission;

public sealed class UpdatePostReplyPermissionHandler(PostAccess access, IUnitOfWork unit)
    : IRequestHandler<UpdatePostReplyPermissionCommand, Unit>
{
    public async Task<Unit> Handle(UpdatePostReplyPermissionCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        if (!r.Actor.IsStaff) throw PostRules.Forbidden();
        post.AllowReplies = r.AllowReplies;
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
