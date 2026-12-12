using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Notification.Application.Features.Notifications.Commands.CreateNotification;

namespace ToeicSpace.Notification.Infrastructure.Consumers;

// One LMS queue and persistence path for both legacy activities and post notifications.
internal static class ClassPostNotification
{
    public static CreateNotificationCommand Map(LmsActivityIntegrationEvent message)
    {
        var p = message.Post ?? throw new ArgumentException("Missing classroom post metadata.");
        var reply = message.Activity == LmsActivity.ClassPostReplyCreated;
        var recipients = message.RecipientIds.Distinct().ToArray();
        if (p.ClassId == Guid.Empty || p.PostId == Guid.Empty || p.PostId != message.RelatedEntityId ||
            message.Id == Guid.Empty || message.OccurredOn == default || recipients.Contains(Guid.Empty) ||
            p.PostType is not ("Announcement" or "Discussion" or "Material" or "Assignment" or "Session") ||
            (p.PostType is "Assignment" or "Material" or "Session" && (p.ReferenceId == null || p.ReferenceId == Guid.Empty)) ||
            (reply && (message.Id != p.ReplyId || p.ReplyAuthorId == null || p.ReplyAuthorId == Guid.Empty ||
                p.AuthorId == p.ReplyAuthorId || recipients.Length != 1 || recipients[0] != p.AuthorId ||
                p.RecipientRole is not ("Admin" or "Teacher" or "User"))) ||
            (!reply && (message.Id != p.PostId || p.ReplyId != null || p.RecipientRole != null)))
            throw new ArgumentException("Invalid classroom post notification.");

        var classroom = Clean(p.ClassName, "của bạn");
        var subject = Clean(p.Title, "");
        var (title, body) = reply
            ? ("Có phản hồi mới về bài đăng của bạn", $"Có người vừa phản hồi bài đăng của bạn trong lớp {classroom}.")
            : p.PostType switch
            {
                "Announcement" => ($"Thông báo mới từ lớp {classroom}", subject.Length == 0
                    ? "Lớp vừa có thông báo mới." : $"Thông báo: {subject}"),
                "Discussion" => ("Bài đăng mới trong lớp", $"Có bài đăng mới trong lớp {classroom}."),
                "Assignment" => ("Bài tập mới", $"Lớp {classroom} vừa có bài tập mới."),
                "Material" => ("Tài liệu mới", $"Lớp {classroom} vừa có tài liệu mới."),
                _ => ("Cập nhật buổi học", $"Lớp {classroom}: {Clean(p.Title, "Lịch học vừa được cập nhật")}.")
            };
        var path = p.RecipientRole switch
        {
            "Teacher" => $"/teacher/classes?class={p.ClassId:D}&view=posts",
            "Admin" => $"/admin/classes/list/{p.ClassId:D}?tab=posts",
            _ => $"/my-classes/{p.ClassId:D}?tab=posts"
        };
        path += $"&postId={p.PostId:D}&postType={p.PostType}";
        if (p.ReferenceId is Guid reference) path += $"&referenceId={reference:D}";
        if (p.ResourceKind is "session" or "meeting" or "schedule" or "room") path += $"&resourceKind={p.ResourceKind}";
        if (p.ReplyId is Guid replyId) path += $"&replyId={replyId:D}";
        return new(recipients, title, body, message.Activity.ToString(), "Classroom", message.Id, p.PostId, path);
    }

    private static string Clean(string? text, string fallback) =>
        string.IsNullOrWhiteSpace(text) || text.Length > 100 || text.Any(char.IsControl) || text.Contains('<')
            ? fallback : text.Trim();
}
