using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.DeleteClassroomMaterial;

public sealed record DeleteClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor) : IRequest;
