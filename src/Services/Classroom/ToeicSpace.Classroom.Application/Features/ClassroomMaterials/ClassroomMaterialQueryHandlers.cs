using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials;

public sealed class ClassroomMaterialQueryHandlers(
    IClassroomMaterialRepository materials,
    IObjectStorageService storage) :
    IRequestHandler<ListClassroomMaterialsQuery, IReadOnlyList<ClassroomMaterialDto>>,
    IRequestHandler<GetClassroomMaterialQuery, ClassroomMaterialDto>,
    IRequestHandler<GetClassroomMaterialDownloadUrlQuery, ClassroomMaterialDownloadDto>
{
    public async Task<IReadOnlyList<ClassroomMaterialDto>> Handle(
        ListClassroomMaterialsQuery request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: false, ct);
        var rows = await materials.ListAsync(
            request.ClassId,
            request.SessionId,
            publishedOnly: !request.Actor.IsAdmin && !request.Actor.IsTeacher,
            ct);
        var result = new List<ClassroomMaterialDto>(rows.Count);
        foreach (var row in rows)
        {
            var accessUrl = row.ObjectKey is not null
                ? await storage.GenerateReadUrlAsync(row.ObjectKey, TimeSpan.FromMinutes(5), ct)
                : null;
            result.Add(ClassroomMaterialRules.ToDto(row, accessUrl));
        }

        return result;
    }

    public async Task<ClassroomMaterialDto> Handle(
        GetClassroomMaterialQuery request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: false, ct);
        var item = await FindAsync(request.ClassId, request.Id, ct);
        EnsurePublishedAccess(item, request.Actor);
        var accessUrl = item.ObjectKey is not null
            ? await storage.GenerateReadUrlAsync(item.ObjectKey, TimeSpan.FromMinutes(5), ct)
            : null;
        return ClassroomMaterialRules.ToDto(item, accessUrl);
    }

    public async Task<ClassroomMaterialDownloadDto> Handle(
        GetClassroomMaterialDownloadUrlQuery request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: false, ct);
        var item = await FindAsync(request.ClassId, request.Id, ct);
        EnsurePublishedAccess(item, request.Actor);
        if (item.ObjectKey is null || item.FileName is null)
            throw ClassRuleException.NotFound();
        var url = await storage.GenerateDownloadUrlAsync(
            item.ObjectKey, item.FileName, TimeSpan.FromMinutes(5), ct);
        return new ClassroomMaterialDownloadDto(url);
    }

    private async Task<ClassroomMaterial> FindAsync(
        Guid classId, Guid id, CancellationToken ct) =>
        await materials.GetAsync(classId, id, ct) ?? throw ClassRuleException.NotFound();

    private static void EnsurePublishedAccess(
        ClassroomMaterial item, ClassroomMaterialActor actor)
    {
        if (!actor.IsAdmin && !actor.IsTeacher && item.Status != "Published")
            throw ClassroomMaterialRules.Forbidden();
    }
}
