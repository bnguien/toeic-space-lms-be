using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

/// <summary>Pushes messaging changes to the recipients' open connections. Never throws: delivery is best effort.</summary>
public interface IMessagingRealtime
{
    Task PublishAsync(MessagingChangeKind kind, MessagingChange change, IReadOnlyCollection<Guid> recipients);
}
