namespace ToeicSpace.Classroom.Domain.Entities;

/// <summary>A plain-text message of a <see cref="Conversation"/>. Messages are immutable once sent.</summary>
public sealed class Message
{
    public const int MaxLength = 2000;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Guid SenderId { get; set; }
    /// <summary>Encrypted at rest (v1:&lt;keyId&gt;:&lt;payload&gt;); only the repository encrypts and decrypts it.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Position in the conversation (1, 2, ...). The cursor of message pages.</summary>
    public long Sequence { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
