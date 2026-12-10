using System.Text.Json.Serialization;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.ChangeAssignmentStatus;

public sealed class ChangeAssignmentStatusCommand : IRequest<ClassAssignmentDto>
{
    public AssignmentStatus Status { get; init; }

    [JsonIgnore]
    public Guid ClassId { get; set; }

    [JsonIgnore]
    public Guid AssignmentId { get; set; }

    [JsonIgnore]
    public Guid ActorId { get; set; }

    [JsonIgnore]
    public bool IsAdmin { get; set; }
}
