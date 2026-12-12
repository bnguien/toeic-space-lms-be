using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.SetClassroomMaterialStatus;

public sealed record SetClassroomMaterialStatusCommand(
    Guid ClassId,
    Guid Id,
    ClassroomActor Actor,
    string Status) : IRequest<ClassroomMaterialDto>;
