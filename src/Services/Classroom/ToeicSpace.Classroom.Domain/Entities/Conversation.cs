namespace ToeicSpace.Classroom.Domain.Entities;

/// <summary>A 1-to-1 conversation between a teacher and a student. One per pair (see <see cref="PairKey"/>).</summary>
public sealed class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Both user ids in a fixed order, unique: a racing get-or-create cannot open a second conversation.</summary>
    public string PairKey { get; set; } = string.Empty;
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastMessageAt { get; set; }

    /// <summary>Sequence of the newest message. Messages are numbered 1, 2, ... per conversation.</summary>
    public long LastSequence { get; set; }

    /// <summary>Concurrency token: two senders cannot take the same sequence number.</summary>
    public Guid Version { get; set; } = Guid.NewGuid();
    public List<ConversationParticipant> Participants { get; set; } = [];

    public static string KeyFor(Guid a, Guid b) =>
        string.CompareOrdinal(a.ToString("N"), b.ToString("N")) <= 0 ? $"{a:N}:{b:N}" : $"{b:N}:{a:N}";
}
