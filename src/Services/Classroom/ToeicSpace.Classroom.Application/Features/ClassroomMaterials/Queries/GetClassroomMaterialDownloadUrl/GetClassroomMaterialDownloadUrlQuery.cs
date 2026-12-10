using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterialDownloadUrl;

public sealed record GetClassroomMaterialDownloadUrlQuery(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor) : IRequest<ClassroomMaterialDownloadDto>;
