using ToeicSpace.Classroom.Application.Common.Authorization;
namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.DeleteClassroomMaterial;

public sealed record DeleteClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomActor Actor) : IRequest;
