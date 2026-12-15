using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IMessagingRepository
{
    /// <summary>
    /// True when the teacher currently teaches (assigned, not unassigned) a class that is not deleted and the student
    /// has an active enrollment in that class. Same membership rules as <c>ClassAccessService</c>.
    /// </summary>
    Task<bool> CanPairAsync(Guid teacherId, Guid studentId, CancellationToken ct);

    /// <summary>Counterparts the user may message now: students of their classes (teacher) or teachers of their classes (student).</summary>
    Task<IReadOnlySet<Guid>> ReachableAsync(Guid userId, bool asTeacher, CancellationToken ct);

    Task<List<MessagingContactDto>> ContactsAsync(Guid userId, bool asTeacher, CancellationToken ct);

    Task<Conversation?> FindByPairAsync(string pairKey, CancellationToken ct);

    /// <summary>The conversation with its participants, only when <paramref name="userId"/> is one of them.</summary>
    Task<Conversation?> FindForParticipantAsync(Guid conversationId, Guid userId, CancellationToken ct);

    /// <summary>Saves a new conversation; when another request created the same pair first, returns that one.</summary>
    Task<Conversation> CreateAsync(Conversation conversation, CancellationToken ct);

    /// <summary>
    /// Saves a message with the next sequence number of the conversation, retrying on a racing sender.
    /// The content is encrypted at rest; the returned DTO carries the plaintext.
    /// </summary>
    Task<MessageDto> AppendAsync(Guid conversationId, Guid senderId, string content, CancellationToken ct);

    Task<DateTime?> LatestMessageAtAsync(Guid conversationId, CancellationToken ct);

    /// <summary>
    /// The user's conversations, newest activity first. Empty conversations are listed only for their creator, unless
    /// <paramref name="conversationId"/> asks for that one conversation.
    /// </summary>
    Task<List<ConversationDto>> ListAsync(Guid userId, IReadOnlySet<Guid> reachable, Guid? conversationId, CancellationToken ct);

    Task<MessagePageDto> MessagesAsync(Guid conversationId, Guid userId, long? before, int limit, CancellationToken ct);

    Task<MessagingUnreadDto> UnreadAsync(Guid userId, CancellationToken ct);
}
