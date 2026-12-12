using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReply;

public sealed class UpdatePostReplyHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<UpdatePostReplyCommand, Unit>
{
    public async Task<Unit> Handle(UpdatePostReplyCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        var reply = await posts.ReplyAsync(post.Id, r.ReplyId, ct) ?? throw PostRules.Missing();
        if (reply.AuthorId != r.Actor.UserId) throw PostRules.Forbidden();
        reply.Content = r.Content.Trim();
        reply.UpdatedAt = DateTime.UtcNow;
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
