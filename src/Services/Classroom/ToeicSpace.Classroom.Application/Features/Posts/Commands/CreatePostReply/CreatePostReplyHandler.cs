using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePostReply;

public sealed class CreatePostReplyHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<CreatePostReplyCommand, Guid>
{
    public async Task<Guid> Handle(CreatePostReplyCommand r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        if (!post.AllowReplies) throw new ClassRuleException("replies_disabled", "Replies are disabled.", 409);
        var reply = new ClassPostReply { PostId = post.Id, AuthorId = r.Actor.UserId, Content = r.Content.Trim() };
        posts.Add(reply);
        // Reject a racing lock or deletion in the same transaction as the reply.
        post.Version = Guid.NewGuid();
        await unit.SaveChangesAsync(ct);
        return reply.Id;
    }
}
