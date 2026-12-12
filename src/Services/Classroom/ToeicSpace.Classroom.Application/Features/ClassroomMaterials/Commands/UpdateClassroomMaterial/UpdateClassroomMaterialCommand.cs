using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UpdateClassroomMaterial;

public sealed record UpdateClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomActor Actor,
    string Title,
    string? Description,
    string Kind,
    Guid? ClassSessionId,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status) : IRequest<ClassroomMaterialDto>;
