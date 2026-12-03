using ToeicSpace.Classroom.Application.DTOs.Classes;

namespace ToeicSpace.Classroom.Application.Features.Classes.Commands.SetClassPaused;

/// <summary>Active → Paused, or Paused → Active, by an Admin or the class's current teacher.</summary>
public sealed record SetClassPausedCommand(Guid ClassId, Guid ActorId, bool IsAdmin, bool Paused) : IRequest<ClassDetailDto>;
