using System.Text.Json.Serialization;
using ToeicSpace.Classroom.Application.DTOs.Classes;

namespace ToeicSpace.Classroom.Application.Features.Classes.Commands.UpdateClassInfo;

/// <summary>Name and description only, for the class's teacher (Admins keep the full PATCH). Code and dates stay.</summary>
public sealed class UpdateClassInfoCommand : IRequest<ClassDetailDto>
{
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }

    [JsonIgnore]
    public Guid ClassId { get; set; }

    [JsonIgnore]
    public Guid ActorId { get; set; }

    [JsonIgnore]
    public bool IsAdmin { get; set; }
}
