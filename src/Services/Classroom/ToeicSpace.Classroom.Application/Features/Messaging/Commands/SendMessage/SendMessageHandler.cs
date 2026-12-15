using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;

public sealed class SendMessageHandler(MessagingAccess access, IMessagingRepository messaging, IMessagingRealtime realtime)
    : IRequestHandler<SendMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(SendMessageCommand r, CancellationToken ct)
    {
        var conversation = await access.RequireConversationAsync(r.ConversationId, r.Actor, ct);
        var other = conversation.Participants.Single(x => x.UserId != r.Actor.UserId);
        // The relationship may have ended since the conversation opened (withdrawn, unassigned, class deleted).
        await access.EnsurePairAsync(r.Actor, other.UserId, ct);
        var dto = await messaging.AppendAsync(conversation.Id, r.Actor.UserId, r.Content!.Trim(), ct);
        // Published after the message is committed; delivery failures never fail the request.
        await realtime.PublishAsync(MessagingChangeKind.MessageCreated,
            new MessagingChange(dto.Id, conversation.Id, r.Actor.UserId, dto.CreatedAt, dto),
            conversation.Participants.Select(x => x.UserId).ToArray());
        return dto;
    }
}
