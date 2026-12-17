namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class ConversationParticipant
{
    public const string TeacherRole = "Teacher";
    public const string StudentRole = "Student";

    public Guid ConversationId { get; set; }
    public Guid UserId { get; set; }

    /// <summary><see cref="TeacherRole"/> or <see cref="StudentRole"/>, fixed when the conversation opens.</summary>
    public string Role { get; set; } = string.Empty;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    /// <summary>CreatedAt of the newest message this participant has read; null when nothing was read yet.</summary>
    public DateTime? LastReadAt { get; set; }
}
