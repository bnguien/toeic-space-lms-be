namespace ToeicSpace.Classroom.Application.Services;

public static class PostNotificationRules
{
    public static Guid[] StaffRecipients(IEnumerable<Guid> targets, Guid? publisher, IReadOnlyCollection<Guid> students) =>
        targets.Where(id => id != Guid.Empty && id != publisher && !students.Contains(id)).Distinct().ToArray();

    public static string? ReplyRecipientRole(Guid author, Guid replyAuthor, string? role, bool active,
        bool assigned, bool enrolled)
    {
        if (author == Guid.Empty || author == replyAuthor || !active) return null;
        return role switch
        {
            "Admin" => "Admin",
            null or "Teacher" when assigned => "Teacher",
            null or "User" when enrolled => "User",
            _ => null
        };
    }
}
