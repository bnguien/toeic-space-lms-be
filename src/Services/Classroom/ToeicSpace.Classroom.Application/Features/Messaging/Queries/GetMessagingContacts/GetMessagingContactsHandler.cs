using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingContacts;

public sealed class GetMessagingContactsHandler(IMessagingRepository messaging)
    : IRequestHandler<GetMessagingContactsQuery, IReadOnlyList<MessagingContactDto>>
{
    public async Task<IReadOnlyList<MessagingContactDto>> Handle(GetMessagingContactsQuery r, CancellationToken ct) =>
        await messaging.ContactsAsync(r.Actor.UserId, MessagingAccess.AsTeacher(r.Actor), ct);
}
