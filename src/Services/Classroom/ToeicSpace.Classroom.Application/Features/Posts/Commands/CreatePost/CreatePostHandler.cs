using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePost;

public sealed class CreatePostHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit)
    : IRequestHandler<CreatePostCommand, Guid>
{
    public async Task<Guid> Handle(CreatePostCommand r, CancellationToken ct)
    {
        await access.CheckAsync(r.ClassId, r.Actor, ct);
        if (r.PostType is not ("Announcement" or "Discussion"))
            throw new ClassRuleException("invalid_post_type", "Only manual post types are allowed.");
        if (r.PostType == "Announcement" && !r.Actor.IsStaff) throw PostRules.Forbidden();
        var ids = r.AttachmentIds ?? [];
        PostRules.RequireBody(r.Content, ids.Length);
        var post = new ClassPost
        {
            ClassId = r.ClassId, AuthorId = r.Actor.UserId, PostType = r.PostType,
            Title = r.Title?.Trim(), Content = r.Content?.Trim() ?? string.Empty
        };
        if (ids.Length > 0)
        {
            var files = await posts.PendingAsync(r.ClassId, r.Actor.UserId, ids, ct);
            if (files.Count != ids.Length)
                throw new ClassRuleException("invalid_attachment", "Attachments must be ready and owned by you.");
            foreach (var file in files)
            {
                file.PostId = post.Id;
                file.Status = "Attached";
            }
        }
        posts.Add(post);
        await unit.SaveChangesAsync(ct);
        return post.Id;
    }
}
