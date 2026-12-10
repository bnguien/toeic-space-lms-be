using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.ListClassroomMaterials;

public sealed class ListClassroomMaterialsHandler(
    IClassroomMaterialRepository materials,
    IObjectStorageService storage)
    : IRequestHandler<ListClassroomMaterialsQuery, IReadOnlyList<ClassroomMaterialDto>>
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
            result.Add(ClassroomMaterialDto.From(row, accessUrl));
        }

        return result;
    }
}
