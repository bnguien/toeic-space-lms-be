using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterialDownloadUrl;

public sealed class GetClassroomMaterialDownloadUrlHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IObjectStorageService storage)
    : IRequestHandler<GetClassroomMaterialDownloadUrlQuery, ClassroomMaterialDownloadDto>
{
    public async Task<ClassroomMaterialDownloadDto> Handle(
        GetClassroomMaterialDownloadUrlQuery request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: false, ct);
        var item = await ClassroomMaterialRules.FindAsync(materials, request.ClassId, request.Id, ct);
        ClassroomMaterialRules.EnsurePublishedAccess(item, request.Actor);
        if (item.ObjectKey is null || item.FileName is null)
            throw ClassRuleException.NotFound();
        var url = await storage.GenerateDownloadUrlAsync(
            item.ObjectKey, item.FileName, TimeSpan.FromMinutes(5), ct);
        return new ClassroomMaterialDownloadDto(url);
    }
}
