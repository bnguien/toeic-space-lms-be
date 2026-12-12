using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Infrastructure.Services.Posts;

// One instance per context. A disposed/rolled-back transaction cannot flush a later unit of work.
internal sealed class PostCommitInterceptor(IClassroomRealtime realtime, ILogger? logger) : DbTransactionInterceptor
{
    private Guid owner;
    private readonly List<(PostChangeKind Kind, PostChange Change)> pending = [];

    internal async Task SavedAsync(Guid? transactionId, List<(PostChangeKind Kind, PostChange Change)> changes)
    {
        if (transactionId == null) { await DeliverAsync(changes); return; }
        if (owner != transactionId) pending.Clear();
        owner = transactionId.Value;
        pending.AddRange(changes);
    }

    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data,
        CancellationToken cancellationToken = default) => FlushAsync(data.TransactionId);

    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData data) =>
        FlushAsync(data.TransactionId).GetAwaiter().GetResult();

    public override Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData data,
        CancellationToken cancellationToken = default) { Discard(data.TransactionId); return Task.CompletedTask; }

    public override void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData data) => Discard(data.TransactionId);

    public override Task TransactionFailedAsync(DbTransaction transaction, TransactionErrorEventData data,
        CancellationToken cancellationToken = default) { Discard(data.TransactionId); return Task.CompletedTask; }

    public override void TransactionFailed(DbTransaction transaction, TransactionErrorEventData data) => Discard(data.TransactionId);

    private void Discard(Guid id)
    {
        if (owner == id) pending.Clear();
    }

    private Task FlushAsync(Guid id)
    {
        if (owner != id || pending.Count == 0) return Task.CompletedTask;
        var changes = pending.ToArray();
        pending.Clear();
        return DeliverAsync(changes);
    }

    private async Task DeliverAsync(IEnumerable<(PostChangeKind Kind, PostChange Change)> changes)
    {
        foreach (var (kind, change) in changes)
        {
            try { await realtime.PublishAsync(kind, change); }
            catch (Exception ex)
            {
                logger?.LogWarning("Classroom delivery failed for {EventId} in {ClassId}: {Failure}",
                    change.EventId, change.ClassId, ex.GetType().Name);
            }
        }
    }
}
