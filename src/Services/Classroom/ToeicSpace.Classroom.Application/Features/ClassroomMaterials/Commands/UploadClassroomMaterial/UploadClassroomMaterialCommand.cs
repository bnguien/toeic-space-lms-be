using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UploadClassroomMaterial;

public sealed record UploadClassroomMaterialCommand(
    Guid ClassId,
    ClassroomActor Actor,
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content) : IRequest<ClassroomMaterialUploadDto>;
