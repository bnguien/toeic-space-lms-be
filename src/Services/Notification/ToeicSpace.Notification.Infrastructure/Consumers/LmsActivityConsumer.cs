using MassTransit;
using MediatR;
using Microsoft.Extensions.Hosting;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Notification.Application.Features.Notifications.Commands.CreateNotification;

namespace ToeicSpace.Notification.Infrastructure.Consumers;

public sealed class LmsActivityConsumer(ISender sender, IHostEnvironment environment) : IConsumer<LmsActivityIntegrationEvent>
{
    public Task Consume(ConsumeContext<LmsActivityIntegrationEvent> context)
    {
        var command = Map(context.Message);
        // A preview outbox message may arrive after an environment change.
        if (context.Message.Activity is LmsActivity.ClassPostCreated or LmsActivity.ClassPostReplyCreated &&
            !environment.IsDevelopment() && !environment.IsEnvironment("Testing") &&
            !string.Equals(Environment.GetEnvironmentVariable("CLASSROOM_POSTS_ENABLED"), "true", StringComparison.OrdinalIgnoreCase))
            command = command with { NavigationPath = null };
        return command.RecipientIds.Count == 0 ? Task.CompletedTask : sender.Send(command, context.CancellationToken);
    }

    public static CreateNotificationCommand Map(LmsActivityIntegrationEvent message)
    {
        if (message.Activity is LmsActivity.ClassPostCreated or LmsActivity.ClassPostReplyCreated)
            return ClassPostNotification.Map(message);

        var (source, title) = message.Activity switch
        {
            LmsActivity.StudentEnrolled => ("Classroom", "Bạn đã được thêm vào lớp"),
            LmsActivity.StudentWithdrawn => ("Classroom", "Bạn đã được rút khỏi lớp"),
            LmsActivity.TeacherAssigned => ("Classroom", "Bạn được phân công phụ trách lớp"),
            LmsActivity.TeacherUnassigned => ("Classroom", "Bạn không còn phụ trách lớp"),
            LmsActivity.ClassTeacherChanged => ("Classroom", "Giáo viên phụ trách lớp đã thay đổi"),
            LmsActivity.ClassStarted => ("Classroom", "Lớp học đã bắt đầu"),
            LmsActivity.ClassCompleted => ("Classroom", "Lớp học đã kết thúc"),
            LmsActivity.ScheduleCreated => ("Classroom", "Lớp có lịch học mới"),
            LmsActivity.SessionAdded => ("Classroom", "Lớp có buổi học mới"),
            LmsActivity.SessionUpdated => ("Classroom", "Thời gian hoặc phòng học đã thay đổi"),
            LmsActivity.SessionCancelled => ("Classroom", "Buổi học đã bị hủy"),
            LmsActivity.InstantMeetingStarted => ("Classroom", "Giáo viên đã mở phòng Google Meet"),
            LmsActivity.InstantMeetingEnded => ("Classroom", "Phòng học trên LMS đã đóng"),
            LmsActivity.MeetChanged => ("Classroom", "Liên kết Google Meet đã thay đổi"),
            LmsActivity.AttendanceAbsent => ("Classroom", "Bạn được ghi nhận vắng mặt"),
            LmsActivity.AttendanceAdjusted => ("Classroom", "Kết quả điểm danh của bạn đã được cập nhật"),
            LmsActivity.ClassUpdated => ("Classroom", "Thông tin lớp học đã thay đổi"),
            LmsActivity.StudentsJoined => ("Classroom", "Lớp của bạn có học viên mới"),
            LmsActivity.AccountActivated => ("Identity", "Tài khoản của bạn đã được kích hoạt"),
            LmsActivity.AccountSuspended => ("Identity", "Tài khoản của bạn đã bị khóa"),
            LmsActivity.AccountUnlocked => ("Identity", "Tài khoản của bạn đã được mở khóa"),
            LmsActivity.PasswordChanged => ("Identity", "Mật khẩu của bạn đã được thay đổi"),
            LmsActivity.RoleChanged => ("Identity", "Quyền truy cập của bạn đã được cập nhật"),
            LmsActivity.GrammarCommentReplied => ("Content", "Có người trả lời bình luận Grammar của bạn"),
            LmsActivity.GradePublished => ("Classroom", "Điểm bài tập đã được công bố"),
            LmsActivity.GradeUnpublished => ("Classroom", "Điểm bài tập đã được gỡ công bố"),
            LmsActivity.AssignmentOverdue => ("Classroom", "Bạn có bài tập quá hạn"),
            LmsActivity.ClassroomMaterialAdded => ("Classroom", "Giáo viên đã thêm học liệu mới"),
            LmsActivity.ClassroomMaterialPublished => ("Classroom", "Học liệu đã được công bố"),
            LmsActivity.AssignmentFeedbackPublished => ("Classroom", "Giáo viên đã gửi nhận xét bài tập"),
            LmsActivity.AssignmentFilesSubmitted => ("Classroom", "Học viên đã nộp bài tập"),
            LmsActivity.AssignmentPublished => ("Classroom", "Lớp có bài tập mới"),
            LmsActivity.ClassPaused => ("Classroom", "Lớp học tạm ngưng"),
            LmsActivity.ClassResumed => ("Classroom", "Lớp học đã hoạt động lại"),
            _ => throw new ArgumentOutOfRangeException(nameof(message.Activity))
        };
        var body = string.IsNullOrWhiteSpace(message.Detail) ? title : $"{title}. {message.Detail}";
        return new(message.RecipientIds, title, body, message.Activity.ToString(), source, message.Id,
            message.RelatedEntityId, message.NavigationPath);
    }
}

public sealed class LmsActivityConsumerDefinition : ConsumerDefinition<LmsActivityConsumer>
{
    public LmsActivityConsumerDefinition() => EndpointName = "notification-lms-activity";
    protected override void ConfigureConsumer(IReceiveEndpointConfigurator endpoint,
        IConsumerConfigurator<LmsActivityConsumer> consumer, IRegistrationContext context) =>
        NotificationConsumerRetry.Configure(endpoint);
}
