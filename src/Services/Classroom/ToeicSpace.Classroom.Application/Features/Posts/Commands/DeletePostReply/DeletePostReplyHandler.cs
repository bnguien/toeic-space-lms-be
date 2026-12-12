using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePostReply;

public sealed class DeletePostReplyHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<DeletePostReplyCommand, Unit>
{
    public async Task<Unit> Handle(DeletePostReplyCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        var reply = await posts.ReplyAsync(post.Id, r.ReplyId, ct) ?? throw PostRules.Missing();
        if (!r.Actor.IsStaff && reply.AuthorId != r.Actor.UserId) throw PostRules.Forbidden();
        reply.DeletedAt = DateTime.UtcNow;
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
