using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

public sealed class MockClassAssignmentEntry
{
    public Guid Id { get; set; }
    /// <summary>Null applies the assignment to every class (handy for demos).</summary>
    public Guid? ClassId { get; set; }
    public string Title { get; set; } = string.Empty;
    public AssignmentKind Kind { get; set; } = AssignmentKind.Test;
    public Guid SourceId { get; set; }
    public DateTime AvailableFrom { get; set; } = DateTime.UtcNow.Date.AddDays(-30);
    public DateTime? DueAt { get; set; }
    public bool RequiresPublication { get; set; }
}
