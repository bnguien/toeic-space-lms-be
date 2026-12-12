using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UpdateClassroomMaterial;

public sealed class UpdateClassroomMaterialHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateClassroomMaterialCommand, ClassroomMaterialDto>
{
    public async Task<ClassroomMaterialDto> Handle(
        UpdateClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: true, ct);
        ClassroomMaterialRules.ValidateMaterial(
            request.ClassId, request.Title, request.Description, request.Kind,
            request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes,
            request.ExternalUrl, request.Status);
        await ClassroomMaterialRules.EnsureSessionAsync(
            materials, request.ClassId, request.ClassSessionId, ct);
        var item = await ClassroomMaterialRules.FindAsync(materials, request.ClassId, request.Id, ct);
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.ClassSessionId = request.ClassSessionId;
        item.Kind = request.Kind;
        item.ObjectKey = request.ObjectKey;
        item.FileName = request.FileName;
        item.ContentType = request.ContentType;
        item.SizeBytes = request.SizeBytes;
        item.ExternalUrl = request.ExternalUrl;
        item.PublisherId = request.Actor.UserId;
        item.Status = request.Status;
        item.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialDto.From(item);
    }
}
