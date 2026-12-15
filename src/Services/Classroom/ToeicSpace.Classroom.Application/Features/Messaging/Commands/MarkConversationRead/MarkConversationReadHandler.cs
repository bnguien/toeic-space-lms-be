using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.MarkConversationRead;

public sealed class MarkConversationReadHandler(MessagingAccess access, IMessagingRepository messaging,
    IUnitOfWork unit, IMessagingRealtime realtime) : IRequestHandler<MarkConversationReadCommand, Unit>
{
    public async Task<Unit> Handle(MarkConversationReadCommand r, CancellationToken ct)
    {
        var conversation = await access.RequireConversationAsync(r.ConversationId, r.Actor, ct);
        var me = conversation.Participants.Single(x => x.UserId == r.Actor.UserId);
        // Read up to the newest stored message, not "now": a message committed a moment later stays unread.
        var newest = await messaging.LatestMessageAtAsync(conversation.Id, ct);
        if (newest == null || me.LastReadAt >= newest) return Unit.Value;
        me.LastReadAt = newest;
        await unit.SaveChangesAsync(ct);
        await realtime.PublishAsync(MessagingChangeKind.ConversationRead,
            new MessagingChange(Guid.NewGuid(), conversation.Id, r.Actor.UserId,
                DateTime.SpecifyKind(newest.Value, DateTimeKind.Utc), null),
            conversation.Participants.Select(x => x.UserId).ToArray());
        return Unit.Value;
    }
}
