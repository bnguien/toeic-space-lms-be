using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.ListClassroomMaterials;

public sealed record ListClassroomMaterialsQuery(
    Guid ClassId,
    Guid? SessionId,
    ClassroomActor Actor) : IRequest<IReadOnlyList<ClassroomMaterialDto>>;
