using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UploadClassroomMaterial;

public sealed class UploadClassroomMaterialHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IObjectStorageService storage)
    : IRequestHandler<UploadClassroomMaterialCommand, ClassroomMaterialUploadDto>
{
    public async Task<ClassroomMaterialUploadDto> Handle(
        UploadClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: true, ct);
        ClassroomMaterialRules.ValidateFile(request.FileName, request.ContentType, request.SizeBytes);
        var fileName = Path.GetFileName(request.FileName);
        var key = $"classroom/{request.ClassId:D}/{Guid.NewGuid():N}/{fileName}";
        await storage.UploadAsync(key, request.Content, request.ContentType, ct);
        return new ClassroomMaterialUploadDto(key, fileName, request.ContentType, request.SizeBytes);
    }
}
