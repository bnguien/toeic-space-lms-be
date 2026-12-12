using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Notification.Infrastructure.Consumers;
using Microsoft.Extensions.Logging.Abstractions;
using ToeicSpace.BuildingBlocks.Pagination;
using ToeicSpace.Notification.Application.DTOs;
using ToeicSpace.Notification.Application.Features.Notifications.Commands.CreateNotification;
using ToeicSpace.Notification.Application.Interfaces;
using ToeicSpace.Notification.Application.Services;
using Xunit;
using NotificationEntity = ToeicSpace.Notification.Domain.Entities.Notification;

namespace ToeicSpace.Notification.Tests;

public sealed class CreateNotificationTests
{
    [Fact]
    public void Every_activity_has_a_stable_type_and_preserves_recipients_and_event_identity()
    {
        foreach (var activity in Enum.GetValues<LmsActivity>())
        {
            var message = new LmsActivityIntegrationEvent(activity, [Guid.NewGuid()], Guid.NewGuid(), "Lớp TOEIC 650");
            if (activity is LmsActivity.ClassPostCreated or LmsActivity.ClassPostReplyCreated)
            {
                var reply = activity == LmsActivity.ClassPostReplyCreated;
                var postId = message.RelatedEntityId!.Value;
                message = message with
                {
                    Id = reply ? message.Id : postId,
                    Post = new(Guid.NewGuid(), message.Detail, postId, "Discussion",
                        message.RecipientIds[0], null, null, null, null,
                        reply ? message.Id : null, reply ? Guid.NewGuid() : null, reply ? "User" : null)
                };
            }
            var command = LmsActivityConsumer.Map(message);
            Assert.Equal(message.Id, command.SourceEventId);
            Assert.Equal(message.RecipientIds, command.RecipientIds);
            Assert.Equal(activity.ToString(), command.Type);
            Assert.Equal(message.RelatedEntityId, command.RelatedEntityId);
            Assert.Contains(message.Detail, command.Body);
            Assert.True(new CreateNotificationValidator().Validate(command).IsValid);
        }
    }

    [Theory]
    [InlineData(LmsActivity.GradePublished, "Điểm bài tập đã được công bố")]
    [InlineData(LmsActivity.GradeUnpublished, "Điểm bài tập đã được gỡ công bố")]
    [InlineData(LmsActivity.AssignmentOverdue, "Bạn có bài tập quá hạn")]
    public void Gradebook_activities_map_to_classroom_source_with_vietnamese_titles(LmsActivity activity, string expectedTitle)
    {
        var classId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var message = new LmsActivityIntegrationEvent(activity, [studentId], classId, "Lớp: TOEIC 650. Bài tập: Mock Test 1.");
        var command = LmsActivityConsumer.Map(message);

        Assert.Equal("Classroom", command.Source);
        Assert.Equal(expectedTitle, command.Title);
        Assert.Equal($"{expectedTitle}. {message.Detail}", command.Body);
        Assert.Equal([studentId], command.RecipientIds);
        Assert.Equal(classId, command.RelatedEntityId);
        Assert.True(new CreateNotificationValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersistsEachRecipientBeforeBestEffortDelivery(bool deliveryFails)
    {
        var repository = new RecordingRepository();
        var realtime = new RecordingRealtime(repository, deliveryFails);
        var delivery = new NotificationDelivery(realtime, repository, NullLogger<NotificationDelivery>.Instance);
        var handler = new CreateNotificationHandler(repository, delivery, TimeProvider.System);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var command = new CreateNotificationCommand([first, second, first], "Tiêu đề", "Nội dung",
            "Created", "Tests", Guid.NewGuid(), null, "/results");

        await handler.Handle(command with { RecipientIds = [first] }, default);
        await handler.Handle(command, default);

        await handler.Handle(command with { Type = "Reminder", RecipientIds = [first] }, default);
        await handler.Handle(command with { SourceEventId = Guid.NewGuid(), RecipientIds = [first] }, default);

        Assert.Equal(4, repository.Rows.Count);
        Assert.Equal(new[] { first, second, first, first }, realtime.Recipients);
        Assert.All(repository.Rows, row => Assert.Null(row.ReadAt));
    }

    [Theory]
    [InlineData("//example.com")]
    [InlineData("/\\example.com")]
    [InlineData("https://example.com")]
    public void RejectsExternalNavigation(string path)
    {
        var command = new CreateNotificationCommand([Guid.NewGuid()], "Tiêu đề", "Nội dung",
            "Created", "Tests", Guid.NewGuid(), null, path);
        Assert.False(new CreateNotificationValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("Announcement", "Thông báo mới từ lớp TOEIC")]
    [InlineData("Discussion", "Bài đăng mới trong lớp")]
    [InlineData("Assignment", "Bài tập mới")]
    [InlineData("Material", "Tài liệu mới")]
    [InlineData("Session", "Cập nhật buổi học")]
    public async Task Post_delivery_recovers_partial_fanout_and_does_not_repeat_push(string type, string title)
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var post = Guid.NewGuid();
        var classroom = Guid.NewGuid();
        var activity = new LmsActivityIntegrationEvent(LmsActivity.ClassPostCreated, [first, second, first], post, "private")
        {
            Id = post, Post = new(classroom, "TOEIC", post, type, first, null, "Thông tin", Guid.NewGuid(), "session")
        };
        var command = LmsActivityConsumer.Map(activity);
        Assert.Equal(title, command.Title);
        Assert.DoesNotContain("private", command.Body);
        Assert.Equal(new[] { first, second }, command.RecipientIds);
        Assert.StartsWith($"/my-classes/{classroom}?tab=posts&postId={post}", command.NavigationPath);
        Assert.True(new CreateNotificationValidator().Validate(command).IsValid);
        var repo = new RecordingRepository();
        var realtime = new RecordingRealtime(repo, true);
        var handler = new CreateNotificationHandler(repo, new NotificationDelivery(realtime, repo,
            NullLogger<NotificationDelivery>.Instance), TimeProvider.System);
        await handler.Handle(command with { RecipientIds = [first] }, default);
        await handler.Handle(command, default);
        await handler.Handle(command, default);
        Assert.Equal(2, repo.Rows.Count);
        Assert.Equal(new[] { first, second }, realtime.Recipients);
        Assert.Equal(1, await repo.CountUnreadAsync(second, default));
    }

    [Fact]
    public void Reply_requires_original_author_and_uses_a_local_deep_link()
    {
        var author = Guid.NewGuid();
        var post = Guid.NewGuid();
        var reply = Guid.NewGuid();
        var data = new ClassroomPostActivity(Guid.NewGuid(), "A", post, "Discussion", author, null, null,
            null, null, reply, Guid.NewGuid(), "Teacher");
        var message = new LmsActivityIntegrationEvent(LmsActivity.ClassPostReplyCreated, [author], post, "")
            { Id = reply, Post = data };
        var command = LmsActivityConsumer.Map(message);
        Assert.StartsWith($"/teacher/classes?class={data.ClassId}", command.NavigationPath);
        Assert.Contains($"replyId={reply}", command.NavigationPath);
        Assert.Throws<ArgumentException>(() => LmsActivityConsumer.Map(message with { RecipientIds = [Guid.NewGuid()] }));
        Assert.Throws<ArgumentException>(() => LmsActivityConsumer.Map(message with { Post = data with { ReplyAuthorId = author } }));
        Assert.Throws<ArgumentException>(() => LmsActivityConsumer.Map(message with { Post = null }));
    }

    private sealed class RecordingRealtime(RecordingRepository repository, bool deliveryFails) : INotificationRealtime
    {
        public List<Guid> Recipients { get; } = [];
        public Task NotificationCreatedAsync(Guid recipientId, NotificationDto notification, CancellationToken ct)
        {
            Assert.Contains(repository.Rows, row => row.Id == notification.Id && row.RecipientId == recipientId);
            Recipients.Add(recipientId);
            if (deliveryFails)
                throw new InvalidOperationException("Transport unavailable.");
            return Task.CompletedTask;
        }
        public Task UnreadCountChangedAsync(Guid recipientId, UnreadCountDto count, CancellationToken ct) =>
            Task.CompletedTask;
    }

    private sealed class RecordingRepository : INotificationRepository
    {
        public List<NotificationEntity> Rows { get; } = [];
        public Task<bool> TryInsertEventNotificationAsync(NotificationEntity notification, CancellationToken ct)
        {
            if (Rows.Any(x => x.Source == notification.Source && x.SourceEventId == notification.SourceEventId
                && x.RecipientId == notification.RecipientId && x.Type == notification.Type))
                return Task.FromResult(false);

            Rows.Add(notification);
            return Task.FromResult(true);
        }

        public Task<int> CountUnreadAsync(Guid recipientId, CancellationToken ct) =>
            Task.FromResult(Rows.Count(x => x.RecipientId == recipientId && !x.ReadAt.HasValue));
        public Task<PaginatedResult<NotificationDto>> ListAsync(Guid recipientId, bool? isRead,
            string? type, int pageIndex, int pageSize, CancellationToken ct) => throw new NotSupportedException();
        public Task<NotificationEntity?> FindAsync(Guid recipientId, Guid id, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<int> MarkReadAsync(Guid recipientId, Guid? id, DateTime readAt, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
