using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Hubs;

// Each node authorizes its own connections, including events received from Redis.
public sealed class ClassroomRealtime(IServiceScopeFactory scopes, IHubContext<ClassroomHub, IClassroomClient> hub,
    IConfiguration configuration, ILogger<ClassroomRealtime> logger) : IClassroomRealtime, IHostedService
{
    private readonly ConcurrentDictionary<(Guid Class, string Connection), ClassroomActor> members = new();
    private readonly Guid node = Guid.NewGuid();
    private ConnectionMultiplexer? redis;
    private RedisChannel channel;
    private sealed record Broadcast(Guid Node, PostChangeKind Kind, PostChange Change);
    private static string Group(Guid id) => $"classroom:{id:D}";

    public async Task StartAsync(CancellationToken ct)
    {
        var mode = configuration["SignalR:Mode"] ?? "SingleInstance";
        if (mode == "SingleInstance") return;
        var prefix = configuration["SignalR:ChannelPrefix"];
        var connection = configuration.GetConnectionString("Redis");
        if (mode != "Redis" || string.IsNullOrWhiteSpace(prefix) || string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Expected SingleInstance or Redis with a channel prefix and Redis connection.");
        channel = RedisChannel.Literal(prefix + ":classroom:changes");
        redis = await ConnectionMultiplexer.ConnectAsync(connection);
        var queue = await redis.GetSubscriber().SubscribeAsync(channel);
        queue.OnMessage(async message =>
        {
            try
            {
                var item = JsonSerializer.Deserialize<Broadcast>(message.Message.ToString());
                if (item != null && item.Node != node) await DeliverAsync(item.Kind, item.Change);
            }
            catch (Exception ex) { logger.LogWarning("Classroom backplane delivery failed: {Failure}", ex.GetType().Name); }
        });
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (redis != null) await redis.DisposeAsync();
    }

    private static async Task CheckAsync(IServiceProvider services, Guid classroom, ClassroomActor actor, CancellationToken ct)
    {
        if (classroom == Guid.Empty) throw ClassRuleException.NotFound();
        await services.GetRequiredService<PostAccess>().CheckAsync(classroom, actor, ct);
        var profile = await services.GetRequiredService<ITeacherReadRepository>().GetByIdAsync(actor.UserId, ct);
        if (profile != null && (profile.Status != "Active" ||
            profile.Role != (actor.IsAdmin ? "Admin" : actor.IsTeacher ? "Teacher" : "User")))
            throw ClassRuleException.NotFound();
    }

    public async Task JoinAsync(Guid classroom, string connection, ClassroomActor actor, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await CheckAsync(scope.ServiceProvider, classroom, actor, ct);
        await hub.Groups.AddToGroupAsync(connection, Group(classroom), ct);
        members[(classroom, connection)] = actor;
        if (ct.IsCancellationRequested) Disconnect(connection);
    }

    public async Task LeaveAsync(Guid classroom, string connection)
    {
        if (members.TryRemove((classroom, connection), out _))
            await hub.Groups.RemoveFromGroupAsync(connection, Group(classroom));
    }

    public void Disconnect(string connection)
    {
        foreach (var key in members.Keys.Where(x => x.Connection == connection)) members.TryRemove(key, out _);
    }

    public async Task PublishAsync(PostChangeKind kind, PostChange change)
    {
        if (redis != null)
        {
            try
            {
                await redis.GetSubscriber().PublishAsync(channel, JsonSerializer.Serialize(new Broadcast(node, kind, change)));
            }
            catch (Exception ex)
            {
                logger.LogWarning("Classroom Redis publish failed for {EventId}: {Failure}", change.EventId, ex.GetType().Name);
            }
        }
        await DeliverAsync(kind, change);
    }

    private async Task DeliverAsync(PostChangeKind kind, PostChange change)
    {
        var targets = members.Where(x => x.Key.Class == change.ClassId).GroupBy(x => x.Value).ToArray();
        if (targets.Length == 0) return;
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var ct = deadline.Token;
        if (kind is not (PostChangeKind.PostDeleted or PostChangeKind.PostVisibilityChanged) &&
            await services.GetRequiredService<IPostRepository>().FindAsync(change.ClassId, change.PostId, ct) == null) return;
        // A blind Clients.Group send would also reach stale memberships and late joiners.
        var connections = new List<string>();
        foreach (var target in targets)
        {
            try
            {
                await CheckAsync(services, change.ClassId, target.Key, ct);
                connections.AddRange(target.Select(x => x.Key.Connection));
            }
            catch (ClassRuleException)
            {
                foreach (var pair in target) await LeaveAsync(change.ClassId, pair.Key.Connection);
                logger.LogInformation("Revoked classroom access {ClassId} for {Count} connections", change.ClassId, target.Count());
            }
        }
        connections.RemoveAll(id => !members.ContainsKey((change.ClassId, id)));
        if (connections.Count == 0) return;
        var client = hub.Clients.Clients(connections);
        await (kind switch
        {
            PostChangeKind.PostCreated => client.PostCreated(change),
            PostChangeKind.PostUpdated => client.PostUpdated(change),
            PostChangeKind.PostDeleted => client.PostDeleted(change),
            PostChangeKind.PostVisibilityChanged => client.PostVisibilityChanged(change),
            PostChangeKind.PostPinnedChanged => client.PostPinnedChanged(change),
            PostChangeKind.PostReplyPermissionChanged => client.PostReplyPermissionChanged(change),
            PostChangeKind.PostHeartChanged => client.PostHeartChanged(change),
            PostChangeKind.PostReplyCreated => client.PostReplyCreated(change),
            PostChangeKind.PostReplyUpdated => client.PostReplyUpdated(change),
            PostChangeKind.PostReplyDeleted => client.PostReplyDeleted(change),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        }).WaitAsync(ct);
    }
}
