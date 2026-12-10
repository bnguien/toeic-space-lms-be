using System.Text.Json.Serialization;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.UpdateAssignment;

/// <summary>
/// Replaces the editable fields. Status changes go through ChangeAssignmentStatus. A drawn practice keeps its
/// questions: send its current source, or give a new assignment to draw again.
/// </summary>
public sealed class UpdateAssignmentCommand : IRequest<ClassAssignmentDto>
{
    public string Title { get; init; } = string.Empty;
    public string? Instructions { get; init; }
    public AssignmentKind Kind { get; init; }
    public Guid SourceId { get; init; }
    public DateTime AvailableFrom { get; init; }
    public DateTime? DueAt { get; init; }

    [JsonIgnore]
    public Guid ClassId { get; set; }

    [JsonIgnore]
    public Guid AssignmentId { get; set; }

    [JsonIgnore]
    public Guid ActorId { get; set; }

    [JsonIgnore]
    public bool IsAdmin { get; set; }
}
