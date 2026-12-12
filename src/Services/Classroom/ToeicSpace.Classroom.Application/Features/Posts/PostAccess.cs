using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Posts;

public sealed record PostActor(Guid UserId, bool IsAdmin, bool IsTeacher, bool IsUser)
{
    public bool Staff => IsAdmin || IsTeacher;
}

public sealed class PostAccess(ClassAccessService classes, IPostRepository posts)
{
    public async Task CheckAsync(Guid classId, PostActor actor, CancellationToken ct)
    {
        if (actor.UserId == Guid.Empty) throw PostRules.Forbidden();
        if (actor.Staff)
            await classes.EnsureStaffAsync(classId, actor.UserId, actor.IsAdmin, ct);
        else
        {
            if (!actor.IsUser) throw PostRules.Forbidden();
            await classes.EnsureStudentAsync(classId, actor.UserId, ct);
            if (!await posts.ExistsClassAsync(classId, ct)) throw ClassRuleException.NotFound();
        }
    }

    public async Task<ClassPost> RequireAsync(Guid classId, Guid postId, PostActor actor, CancellationToken ct)
    {
        await CheckAsync(classId, actor, ct);
        return await posts.FindAsync(classId, postId, ct) ?? throw PostRules.Missing();
    }
}
