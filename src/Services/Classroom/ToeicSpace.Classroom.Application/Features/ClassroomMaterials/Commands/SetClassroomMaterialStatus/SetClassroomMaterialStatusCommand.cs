using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.SetClassroomMaterialStatus;

public sealed record SetClassroomMaterialStatusCommand(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor,
    string Status) : IRequest<ClassroomMaterialDto>;
