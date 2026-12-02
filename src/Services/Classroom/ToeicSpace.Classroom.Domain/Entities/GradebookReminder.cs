namespace ToeicSpace.Classroom.Domain.Entities;

/// <summary>Tracks overdue-assignment reminders already queued for a student so each is sent at most once.</summary>
public sealed class GradebookReminder
{
    public Guid ClassId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid StudentId { get; set; }
    public DateTime SentAt { get; set; }
}
