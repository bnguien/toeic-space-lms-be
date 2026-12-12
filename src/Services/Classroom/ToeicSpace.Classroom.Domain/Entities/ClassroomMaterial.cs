namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class ClassroomMaterial
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClassId { get; set; }
    public Guid? ClassSessionId { get; set; }
    // Transient publisher for the current write. The original creator is immutable.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public Guid? PublisherId { get; set; }
    public Guid CreatedBy { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Kind { get; set; } = "Link";
    public string? ObjectKey { get; set; }
    public string? ExternalUrl { get; set; }
    public string? FileName { get; set; }
    public string? ContentType { get; set; }
    public long? SizeBytes { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
