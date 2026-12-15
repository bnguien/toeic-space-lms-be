using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.StartConversation;

public sealed class StartConversationHandler(MessagingAccess access, IMessagingRepository messaging)
    : IRequestHandler<StartConversationCommand, ConversationDto>
{
    public async Task<ConversationDto> Handle(StartConversationCommand r, CancellationToken ct)
    {
        await access.EnsurePairAsync(r.Actor, r.UserId, ct);
        var key = Conversation.KeyFor(r.Actor.UserId, r.UserId);
        var conversation = await messaging.FindByPairAsync(key, ct);
        if (conversation == null)
        {
            var mine = MessagingAccess.RoleOf(r.Actor);
            var theirs = mine == ConversationParticipant.TeacherRole
                ? ConversationParticipant.StudentRole : ConversationParticipant.TeacherRole;
            var now = DateTime.UtcNow;
            var created = new Conversation { PairKey = key, CreatedBy = r.Actor.UserId, CreatedAt = now };
            created.Participants.Add(new ConversationParticipant
                { ConversationId = created.Id, UserId = r.Actor.UserId, Role = mine, JoinedAt = now });
            created.Participants.Add(new ConversationParticipant
                { ConversationId = created.Id, UserId = r.UserId, Role = theirs, JoinedAt = now });
            conversation = await messaging.CreateAsync(created, ct);
        }
        return (await messaging.ListAsync(r.Actor.UserId, new HashSet<Guid> { r.UserId }, conversation.Id, ct))
            .SingleOrDefault() ?? throw MessagingAccess.Missing();
    }
}
