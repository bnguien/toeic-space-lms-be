namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class ClassPostReaction
{
    public Guid PostId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
