using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterial;

public sealed record GetClassroomMaterialQuery(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor) : IRequest<ClassroomMaterialDto>;
