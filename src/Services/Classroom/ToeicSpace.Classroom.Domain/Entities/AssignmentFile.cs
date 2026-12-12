namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class AssignmentFile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AssignmentId { get; init; }
    public Guid UploadedBy { get; init; }
    public bool IsInstruction { get; init; }
    public Guid? SubmissionId { get; set; }
    public bool Removed { get; set; }
    public string ObjectKey { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTime UploadedAt { get; init; }
}
