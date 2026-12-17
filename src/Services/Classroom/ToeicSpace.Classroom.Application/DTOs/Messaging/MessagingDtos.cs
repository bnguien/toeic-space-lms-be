namespace ToeicSpace.Classroom.Application.DTOs.Messaging;

/// <summary>The other participant. Role is Teacher or Student.</summary>
public sealed record ConversationUserDto(Guid Id, string Name, string? AvatarUrl, string Role);

public sealed record MessageDto(Guid Id, Guid ConversationId, Guid SenderId, string Content, long Sequence, DateTime CreatedAt);

/// <summary>
/// One row of the inbox. <c>CanSend</c> is false when the teacher/student relationship ended (history stays readable).
/// </summary>
public sealed record ConversationDto(Guid Id, ConversationUserDto Counterpart, MessageDto? LastMessage, int UnreadCount,
    DateTime? LastReadAt, DateTime? CounterpartLastReadAt, bool CanSend, DateTime CreatedAt, DateTime UpdatedAt);

/// <summary>
/// Messages oldest first (newest last). When <c>HasMore</c>, pass <c>NextBefore</c> as <c>before</c> to read older ones.
/// </summary>
public sealed record MessagePageDto(IReadOnlyList<MessageDto> Items, bool HasMore, long? NextBefore,
    DateTime? CounterpartLastReadAt);

/// <summary>Someone the viewer may message, with the shared classes and the existing conversation if any.</summary>
public sealed record MessagingContactDto(Guid Id, string Name, string? AvatarUrl, string Role,
    IReadOnlyList<string> Classes, Guid? ConversationId);

public sealed record MessagingUnreadDto(int Conversations, int Messages);

public enum MessagingChangeKind { MessageCreated, ConversationRead }

/// <summary>
/// Realtime payload. MessageCreated carries the message (participants are fixed and may always read their history);
/// ConversationRead carries the reader in ActorId and the new LastReadAt in OccurredAt.
/// </summary>
public sealed record MessagingChange(Guid EventId, Guid ConversationId, Guid ActorId, DateTime OccurredAt, MessageDto? Message);
