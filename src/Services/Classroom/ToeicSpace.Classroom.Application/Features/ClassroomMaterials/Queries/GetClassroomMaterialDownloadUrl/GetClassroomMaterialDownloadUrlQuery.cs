using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterialDownloadUrl;

public sealed record GetClassroomMaterialDownloadUrlQuery(
    Guid ClassId,
    Guid Id,
    ClassroomActor Actor) : IRequest<ClassroomMaterialDownloadDto>;
