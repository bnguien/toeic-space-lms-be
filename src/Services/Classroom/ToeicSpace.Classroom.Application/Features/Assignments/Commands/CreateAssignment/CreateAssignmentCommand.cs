using System.Text.Json.Serialization;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;

public sealed class CreateAssignmentCommand : IRequest<ClassAssignmentDto>
{
    public string Title { get; init; } = string.Empty;
    public string? Instructions { get; init; }
    public AssignmentKind Kind { get; init; }

    /// <summary>Tests: the published test to give.</summary>
    public Guid? SourceId { get; init; }

    /// <summary>Practice: what to draw; the drawn set becomes the source.</summary>
    public PracticeDrawInput? Practice { get; init; }

    public DateTime AvailableFrom { get; init; }
    public int? MaxAttempts { get; init; }
    public DateTime? DueAt { get; init; }
    public DateTime? CloseAt { get; init; }
    public decimal? MaxScore { get; init; }

    public AssignmentStatus Status { get; init; } = AssignmentStatus.Draft;

    [JsonIgnore]
    public Guid ClassId { get; set; }

    [JsonIgnore]
    public Guid ActorId { get; set; }

    [JsonIgnore]
    public bool IsAdmin { get; set; }
}
