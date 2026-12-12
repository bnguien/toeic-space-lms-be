using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterial;

public sealed record GetClassroomMaterialQuery(
    Guid ClassId,
    Guid Id,
    ClassroomActor Actor) : IRequest<ClassroomMaterialDto>;
