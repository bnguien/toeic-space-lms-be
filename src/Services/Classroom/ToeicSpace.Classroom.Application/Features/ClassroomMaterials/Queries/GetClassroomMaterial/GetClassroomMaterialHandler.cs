using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterial;

public sealed class GetClassroomMaterialHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IObjectStorageService storage)
    : IRequestHandler<GetClassroomMaterialQuery, ClassroomMaterialDto>
{
    public async Task<ClassroomMaterialDto> Handle(
        GetClassroomMaterialQuery request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: false, ct);
        var item = await ClassroomMaterialRules.FindAsync(materials, request.ClassId, request.Id, ct);
        ClassroomMaterialRules.EnsurePublishedAccess(item, request.Actor);
        var accessUrl = item.ObjectKey is not null
            ? await storage.GenerateReadUrlAsync(item.ObjectKey, TimeSpan.FromMinutes(5), ct)
            : null;
        return ClassroomMaterialDto.From(item, accessUrl);
    }
}
