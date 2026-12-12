using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class LmsOutboxDispatcherTests
{
    [Theory]
    [InlineData(LmsActivity.StudentEnrolled)]
    [InlineData(LmsActivity.InstantMeetingStarted)]
    [InlineData(LmsActivity.InstantMeetingEnded)]
    [InlineData(LmsActivity.ClassPostCreated)]
    [InlineData(LmsActivity.ClassPostReplyCreated)]
    public async Task Message_is_retried_with_the_same_event_type_and_identity(LmsActivity activity)
    {
        var services = new ServiceCollection();
        var databaseName = Guid.NewGuid().ToString();
        services.AddDbContext<ClassroomDbContext>(options => options.UseInMemoryDatabase(databaseName));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();

        var id = Guid.Parse("fbb7620d-4018-49f5-b539-7e09272a99eb");
        var recipient = Guid.Parse("187f12eb-bba6-4afe-bdeb-84c5b36ff60a");
        db.Set<LmsOutboxMessage>().Add(new()
        {
            Id = id,
            OccurredOn = new DateTime(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc),
            Contract = "LmsActivityIntegrationEvent",
            Payload = """
                {"Activity":"StudentEnrolled","RecipientIds":["187f12eb-bba6-4afe-bdeb-84c5b36ff60a"],"RelatedEntityId":null,"Detail":"legacy","Id":"fbb7620d-4018-49f5-b539-7e09272a99eb","OccurredOn":"2026-12-11T07:00:00Z"}
                """.Replace("StudentEnrolled", activity.ToString())
        });
        if (activity is LmsActivity.ClassPostCreated or LmsActivity.ClassPostReplyCreated)
        {
            var row = db.Set<LmsOutboxMessage>().Local.Single();
            var reply = activity == LmsActivity.ClassPostReplyCreated;
            var postId = reply ? Guid.NewGuid() : id;
            row.Payload = System.Text.Json.JsonSerializer.Serialize(new LmsActivityIntegrationEvent(
                activity, [recipient], postId, "legacy")
            {
                Id = id, OccurredOn = row.OccurredOn, Post = new(Guid.NewGuid(), "Class", postId, "Discussion",
                    recipient, null, null, null, null, reply ? id : null, reply ? Guid.NewGuid() : null, reply ? "User" : null)
            });
        }
        await db.SaveChangesAsync();

        var bus = DispatchProxy.Create<IBus, RecordingBus>();
        var recording = (RecordingBus)(object)bus;
        using var dispatcher = new LmsOutboxDispatcher<ClassroomDbContext, LmsActivityIntegrationEvent>(
            provider.GetRequiredService<IServiceScopeFactory>(), bus, NullLogger<LmsOutboxDispatcher<ClassroomDbContext, LmsActivityIntegrationEvent>>.Instance);

        await dispatcher.DispatchPendingAsync(default);
        var failed = await db.Set<LmsOutboxMessage>().AsNoTracking().SingleAsync();
        Assert.Equal(1, failed.Attempts);
        Assert.Null(failed.ProcessedOn);

        await dispatcher.DispatchPendingAsync(default);
        var succeeded = await db.Set<LmsOutboxMessage>().AsNoTracking().SingleAsync();
        Assert.Equal(1, succeeded.Attempts);
        Assert.NotNull(succeeded.ProcessedOn);

        await dispatcher.DispatchPendingAsync(default);
        Assert.Equal(2, recording.Calls.Count);
        Assert.All(recording.Calls, call =>
        {
            Assert.Equal(typeof(LmsActivityIntegrationEvent), call.Contract);
            var message = Assert.IsType<LmsActivityIntegrationEvent>(call.Message);
            Assert.Equal(id, message.Id);
            Assert.Equal(recipient, Assert.Single(message.RecipientIds));
            Assert.Equal(activity, message.Activity);
            if (activity is LmsActivity.ClassPostCreated or LmsActivity.ClassPostReplyCreated)
                Assert.Equal(id, message.Post!.ReplyId ?? message.Post.PostId);
            Assert.Equal("legacy", message.Detail);
            Assert.Equal(succeeded.OccurredOn, message.OccurredOn);
        });
    }

    public class RecordingBus : DispatchProxy
    {
        public List<(object? Message, object? Contract)> Calls { get; } = [];

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IBus.Publish), method?.Name);
            Assert.NotNull(args);
            Calls.Add((args[0], args[1]));
            return Calls.Count == 1
                ? Task.FromException(new InvalidOperationException("Simulated publish failure."))
                : Task.CompletedTask;
        }
    }
}
