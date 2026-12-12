using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.DeleteClassroomMaterial;

public sealed class DeleteClassroomMaterialHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IObjectStorageService storage,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteClassroomMaterialCommand>
{
    public async Task Handle(DeleteClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: true, ct);
        var item = await ClassroomMaterialRules.FindAsync(materials, request.ClassId, request.Id, ct);
        if (item.ObjectKey is not null)
            await storage.DeleteAsync(item.ObjectKey, ct);
        materials.Remove(item);
        await unitOfWork.SaveChangesAsync(ct);
    }
}
