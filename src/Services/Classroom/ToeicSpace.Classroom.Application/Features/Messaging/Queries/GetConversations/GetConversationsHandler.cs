using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversations;

public sealed class GetConversationsHandler(IMessagingRepository messaging)
    : IRequestHandler<GetConversationsQuery, IReadOnlyList<ConversationDto>>
{
    public async Task<IReadOnlyList<ConversationDto>> Handle(GetConversationsQuery r, CancellationToken ct)
    {
        var teacher = MessagingAccess.AsTeacher(r.Actor);
        var reachable = await messaging.ReachableAsync(r.Actor.UserId, teacher, ct);
        return await messaging.ListAsync(r.Actor.UserId, reachable, null, ct);
    }
}
