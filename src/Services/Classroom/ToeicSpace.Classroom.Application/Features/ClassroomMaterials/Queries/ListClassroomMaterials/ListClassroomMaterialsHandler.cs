using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.ListClassroomMaterials;

public sealed class ListClassroomMaterialsHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IObjectStorageService storage)
    : IRequestHandler<ListClassroomMaterialsQuery, IReadOnlyList<ClassroomMaterialDto>>
{
    public async Task<IReadOnlyList<ClassroomMaterialDto>> Handle(
        ListClassroomMaterialsQuery request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: false, ct);
        var rows = await materials.ListAsync(
            request.ClassId,
            request.SessionId,
            publishedOnly: !request.Actor.IsStaff,
            ct);
        var result = new List<ClassroomMaterialDto>(rows.Count);
        foreach (var row in rows)
        {
            var accessUrl = row.ObjectKey is not null
                ? await storage.GenerateReadUrlAsync(row.ObjectKey, TimeSpan.FromMinutes(5), ct)
                : null;
            result.Add(ClassroomMaterialDto.From(row, accessUrl));
        }

        return result;
    }
}
