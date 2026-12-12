using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Domain.Entities;

/// <summary>
/// Work given to a class: an Assessment test, or a practice set drawn for this assignment (<see cref="SourceId"/>),
/// with an availability window and an optional attempt limit. Assessment owns attempts. Source title,
/// question count and duration are snapshots taken when the source is linked.
/// </summary>
public sealed class ClassAssignment
{
    public const int TitleMaxLength = 200;
    public const int InstructionsMaxLength = 2000;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClassId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public AssignmentKind Kind { get; set; }
    public Guid? SourceId { get; set; }
    public string SourceTitle { get; set; } = string.Empty;
    public int QuestionCount { get; set; }
    public int DurationMinutes { get; set; }
    public DateTime AvailableFrom { get; set; }
    public int? MaxAttempts { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CloseAt { get; set; }
    public decimal? MaxScore { get; set; }
    public Guid Revision { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Draft;
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid UpdatedBy { get; set; }

    public static void ValidateWindow(DateTime availableFrom, DateTime? dueAt, DateTime? closeAt = null)
    {
        if (dueAt is { } due && due <= availableFrom)
            throw new ClassRuleException("invalid_assignment_window", "Due date must be after the available date.");
        if (closeAt is { } close && (dueAt is null || close < dueAt))
            throw new ClassRuleException("invalid_assignment_window", "Closing requires a due date and cannot be before it.");
    }

    public void SetStatus(AssignmentStatus status, DateTime now)
    {
        if (status == AssignmentStatus.Published && Status != AssignmentStatus.Published)
            PublishedAt = now;
        Status = status;
    }

    public void Touch(Guid actorId, DateTime now)
    {
        UpdatedAt = now;
        Revision = Guid.NewGuid();
        UpdatedBy = actorId;
    }

    public bool IsOpenAt(DateTime now) => Status == AssignmentStatus.Published && AvailableFrom <= now && !IsClosedAt(now);

    public bool IsClosedAt(DateTime now) => CloseAt is { } close && now >= close;
}
