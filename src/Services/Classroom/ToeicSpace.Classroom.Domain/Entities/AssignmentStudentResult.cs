namespace ToeicSpace.Classroom.Domain.Entities;

/// <summary>One effective file grade or private assessment feedback per assignment and student.</summary>
public sealed class AssignmentStudentResult
{
    public const int FeedbackMaxLength = 2000;

    public Guid AssignmentId { get; init; }
    public Guid StudentId { get; init; }
    public Guid? EffectiveSubmissionId { get; set; }
    public string? Feedback { get; set; }
    public Guid? FeedbackBy { get; set; }
    public DateTime? FeedbackAt { get; set; }
}
