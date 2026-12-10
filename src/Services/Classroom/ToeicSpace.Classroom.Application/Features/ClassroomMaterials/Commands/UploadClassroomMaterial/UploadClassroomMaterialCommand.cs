using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UploadClassroomMaterial;

public sealed record UploadClassroomMaterialCommand(
    Guid ClassId,
    ClassroomMaterialActor Actor,
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content) : IRequest<ClassroomMaterialUploadDto>;
