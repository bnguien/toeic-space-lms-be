using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingUnread;

public sealed class GetMessagingUnreadHandler(IMessagingRepository messaging)
    : IRequestHandler<GetMessagingUnreadQuery, MessagingUnreadDto>
{
    public Task<MessagingUnreadDto> Handle(GetMessagingUnreadQuery r, CancellationToken ct)
    {
        MessagingAccess.AsTeacher(r.Actor);
        return messaging.UnreadAsync(r.Actor.UserId, ct);
    }
}
