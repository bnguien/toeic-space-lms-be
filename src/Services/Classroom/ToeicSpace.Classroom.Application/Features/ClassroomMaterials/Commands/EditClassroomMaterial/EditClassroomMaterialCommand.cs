using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.EditClassroomMaterial;

public sealed record EditClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomActor Actor,
    string Title,
    string? Description,
    Guid? ClassSessionId,
    string Kind,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status) : IRequest<ClassroomMaterialDto>;
