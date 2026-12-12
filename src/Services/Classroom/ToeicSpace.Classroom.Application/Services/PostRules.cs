using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Services;

internal static class PostRules
{
    public static ClassRuleException Forbidden() => new("forbidden_post", "Operation not allowed.", 403);
    public static ClassRuleException Missing() => new("post_not_found", "Post or related resource not found.", 404);

    public static void RequireAuthor(ClassPost post, ClassroomActor actor)
    {
        if (post.AuthorId != actor.UserId || post.PostType is not ("Discussion" or "Announcement")
            || (!actor.IsStaff && post.PostType != "Discussion")) throw Forbidden();
    }

    public static void RequireBody(string? content, int files)
    {
        if (string.IsNullOrWhiteSpace(content) && files == 0)
            throw new ClassRuleException("empty_post", "Provide text or an attachment.");
    }

    public static bool Plain(string? value) => value == null ||
        (!value.Contains('<') && !value.Any(c => char.IsControl(c) && c is not ('\t' or '\r' or '\n')));
}
