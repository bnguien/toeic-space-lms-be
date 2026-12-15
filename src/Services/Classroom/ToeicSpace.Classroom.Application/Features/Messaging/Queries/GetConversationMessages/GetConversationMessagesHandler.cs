using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversationMessages;

public sealed class GetConversationMessagesHandler(MessagingAccess access, IMessagingRepository messaging)
    : IRequestHandler<GetConversationMessagesQuery, MessagePageDto>
{
    public async Task<MessagePageDto> Handle(GetConversationMessagesQuery r, CancellationToken ct)
    {
        var conversation = await access.RequireConversationAsync(r.ConversationId, r.Actor, ct);
        return await messaging.MessagesAsync(conversation.Id, r.Actor.UserId, r.Before, r.Limit, ct);
    }
}
