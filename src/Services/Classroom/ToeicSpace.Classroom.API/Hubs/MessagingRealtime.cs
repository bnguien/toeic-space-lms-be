using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;
using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.API.Hubs;

/// <summary>
/// Tracks which user owns each MessagingHub connection and delivers changes only to the given recipients.
/// Same deployment modes as ClassroomRealtime: SingleInstance (default) or Redis with SignalR:ChannelPrefix.
/// </summary>
public sealed class MessagingRealtime(IHubContext<MessagingHub, IMessagingClient> hub, IConfiguration configuration,
    ILogger<MessagingRealtime> logger) : IMessagingRealtime, IHostedService
{
    private readonly ConcurrentDictionary<string, Guid> connections = new();
    private readonly Guid node = Guid.NewGuid();
    private ConnectionMultiplexer? redis;
    private RedisChannel channel;
    private sealed record Broadcast(Guid Node, MessagingChangeKind Kind, MessagingChange Change, Guid[] Recipients);

    public async Task StartAsync(CancellationToken ct)
    {
        var mode = configuration["SignalR:Mode"] ?? "SingleInstance";
        if (mode == "SingleInstance") return;
        var prefix = configuration["SignalR:ChannelPrefix"];
        var connection = configuration.GetConnectionString("Redis");
        if (mode != "Redis" || string.IsNullOrWhiteSpace(prefix) || string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Expected SingleInstance or Redis with a channel prefix and Redis connection.");
        channel = RedisChannel.Literal(prefix + ":classroom:messages");
        redis = await ConnectionMultiplexer.ConnectAsync(connection);
        var queue = await redis.GetSubscriber().SubscribeAsync(channel);
        queue.OnMessage(async message =>
        {
            try
            {
                var item = JsonSerializer.Deserialize<Broadcast>(message.Message.ToString());
                if (item != null && item.Node != node) await DeliverAsync(item.Kind, item.Change, item.Recipients);
            }
            catch (Exception ex) { logger.LogWarning("Messaging backplane delivery failed: {Failure}", ex.GetType().Name); }
        });
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (redis != null) await redis.DisposeAsync();
    }

    public int ConnectionCount => connections.Count;

    public void Add(string connection, Guid userId) => connections[connection] = userId;

    public void Remove(string connection) => connections.TryRemove(connection, out _);

    public async Task PublishAsync(MessagingChangeKind kind, MessagingChange change, IReadOnlyCollection<Guid> recipients)
    {
        var targets = recipients.Distinct().ToArray();
        if (redis != null)
        {
            try
            {
                await redis.GetSubscriber().PublishAsync(channel,
                    JsonSerializer.Serialize(new Broadcast(node, kind, change, targets)));
            }
            catch (Exception ex)
            {
                logger.LogWarning("Messaging Redis publish failed for {EventId}: {Failure}", change.EventId, ex.GetType().Name);
            }
        }
        try { await DeliverAsync(kind, change, targets); }
        catch (Exception ex)
        {
            logger.LogWarning("Messaging delivery failed for {EventId} in {ConversationId}: {Failure}",
                change.EventId, change.ConversationId, ex.GetType().Name);
        }
    }

    private async Task DeliverAsync(MessagingChangeKind kind, MessagingChange change, IReadOnlyCollection<Guid> recipients)
    {
        var ids = connections.Where(x => recipients.Contains(x.Value)).Select(x => x.Key).ToList();
        if (ids.Count == 0) return;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var client = hub.Clients.Clients(ids);
        await (kind switch
        {
            MessagingChangeKind.MessageCreated => client.MessageCreated(change),
            MessagingChangeKind.ConversationRead => client.ConversationRead(change),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        }).WaitAsync(deadline.Token);
    }
}
