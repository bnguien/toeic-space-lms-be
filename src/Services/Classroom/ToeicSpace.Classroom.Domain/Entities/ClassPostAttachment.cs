namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class ClassPostAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PostId { get; set; }
    public Guid ClassId { get; set; }
    public Guid UploadedBy { get; set; }
    public string ObjectKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
