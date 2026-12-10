using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.ListClassroomMaterials;

public sealed record ListClassroomMaterialsQuery(
    Guid ClassId,
    Guid? SessionId,
    ClassroomMaterialActor Actor) : IRequest<IReadOnlyList<ClassroomMaterialDto>>;
