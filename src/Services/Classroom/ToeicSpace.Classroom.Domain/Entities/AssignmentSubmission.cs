namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class AssignmentSubmission
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AssignmentId { get; init; }
    public Guid StudentId { get; init; }
    public Guid RequestId { get; init; }
    public int Version { get; init; }
    public DateTime SubmittedAt { get; init; }
    public bool IsLate { get; init; }
    public decimal? Score { get; set; }
    public Guid? GradedBy { get; set; }
    public DateTime? GradedAt { get; set; }
    public string? Feedback { get; set; }
    public Guid? FeedbackBy { get; set; }
    public DateTime? FeedbackAt { get; set; }
    public ICollection<AssignmentFile> Files { get; } = new List<AssignmentFile>();
}
