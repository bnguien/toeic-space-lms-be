using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversation;

public sealed class GetConversationHandler(MessagingAccess access, IMessagingRepository messaging)
    : IRequestHandler<GetConversationQuery, ConversationDto>
{
    public async Task<ConversationDto> Handle(GetConversationQuery r, CancellationToken ct)
    {
        var conversation = await access.RequireConversationAsync(r.ConversationId, r.Actor, ct);
        var reachable = await messaging.ReachableAsync(r.Actor.UserId, MessagingAccess.AsTeacher(r.Actor), ct);
        return (await messaging.ListAsync(r.Actor.UserId, reachable, conversation.Id, ct)).SingleOrDefault()
            ?? throw MessagingAccess.Missing();
    }
}
