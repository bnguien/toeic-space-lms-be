using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

/// <summary>An assignment given to a class. Supplied by IClassAssignmentSource (mock until Class Assignments ships).</summary>
public sealed record ClassAssignmentRef(
    Guid AssignmentId,
    Guid ClassId,
    string Title,
    AssignmentKind Kind,
    Guid SourceId,
    DateTime AvailableFrom,
    DateTime? DueAt,
    bool RequiresPublication, DateTime? CloseAt = null, decimal? MaxScore = null);
