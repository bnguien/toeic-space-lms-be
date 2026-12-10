using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.CreateClassroomMaterial;

public sealed record CreateClassroomMaterialCommand(
    Guid ClassId,
    ClassroomMaterialActor Actor,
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
