using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.CreateClassroomMaterial;

public sealed class CreateClassroomMaterialHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateClassroomMaterialCommand, ClassroomMaterialDto>
{
    public async Task<ClassroomMaterialDto> Handle(
        CreateClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: true, ct);
        ClassroomMaterialRules.ValidateMaterial(
            request.ClassId, request.Title, request.Description, request.Kind,
            request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes,
            request.ExternalUrl, request.Status);
        await ClassroomMaterialRules.EnsureSessionAsync(
            materials, request.ClassId, request.ClassSessionId, ct);
        var now = DateTime.UtcNow;
        var item = new ClassroomMaterial
        {
            ClassId = request.ClassId,
            ClassSessionId = request.ClassSessionId,
            CreatedBy = request.Actor.UserId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Kind = request.Kind,
            ObjectKey = request.ObjectKey,
            FileName = request.FileName,
            ContentType = request.ContentType,
            SizeBytes = request.SizeBytes,
            ExternalUrl = request.ExternalUrl,
            Status = request.Status,
            CreatedAt = now,
            UpdatedAt = now
        };
        materials.Add(item);
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialDto.From(item);
    }
}
