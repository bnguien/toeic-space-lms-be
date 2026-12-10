using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials;

public sealed class ClassroomMaterialCommandHandlers(
    IClassroomMaterialRepository materials,
    IUnitOfWork unitOfWork,
    IObjectStorageService storage) :
    IRequestHandler<UploadClassroomMaterialCommand, ClassroomMaterialUploadDto>,
    IRequestHandler<CreateClassroomMaterialCommand, ClassroomMaterialDto>,
    IRequestHandler<UpdateClassroomMaterialCommand, ClassroomMaterialDto>,
    IRequestHandler<SetClassroomMaterialStatusCommand, ClassroomMaterialDto>,
    IRequestHandler<EditClassroomMaterialCommand, ClassroomMaterialDto>,
    IRequestHandler<DeleteClassroomMaterialCommand>
{
    public async Task<ClassroomMaterialUploadDto> Handle(
        UploadClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: true, ct);
        ClassroomMaterialRules.ValidateFile(request.FileName, request.ContentType, request.SizeBytes);
        var fileName = Path.GetFileName(request.FileName);
        var key = $"classroom/{request.ClassId:D}/{Guid.NewGuid():N}/{fileName}";
        await storage.UploadAsync(key, request.Content, request.ContentType, ct);
        return new ClassroomMaterialUploadDto(key, fileName, request.ContentType, request.SizeBytes);
    }

    public async Task<ClassroomMaterialDto> Handle(
        CreateClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: true, ct);
        ValidateRequest(request);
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
        return ClassroomMaterialRules.ToDto(item);
    }

    public async Task<ClassroomMaterialDto> Handle(
        UpdateClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: true, ct);
        ValidateRequest(request);
        await ClassroomMaterialRules.EnsureSessionAsync(
            materials, request.ClassId, request.ClassSessionId, ct);
        var item = await FindAsync(request.ClassId, request.Id, ct);
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.ClassSessionId = request.ClassSessionId;
        item.Kind = request.Kind;
        item.ObjectKey = request.ObjectKey;
        item.FileName = request.FileName;
        item.ContentType = request.ContentType;
        item.SizeBytes = request.SizeBytes;
        item.ExternalUrl = request.ExternalUrl;
        item.Status = request.Status;
        item.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialRules.ToDto(item);
    }

    public async Task<ClassroomMaterialDto> Handle(
        SetClassroomMaterialStatusCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: true, ct);
        if (request.Status is not ("Draft" or "Published"))
            throw new ClassRuleException("invalid_material_status", "Status must be Draft or Published.");
        var item = await FindAsync(request.ClassId, request.Id, ct);
        item.Status = request.Status;
        item.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialRules.ToDto(item);
    }

    public async Task<ClassroomMaterialDto> Handle(
        EditClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: true, ct);
        ClassroomMaterialRules.ValidateEdit(request.Title, request.Description);
        await ClassroomMaterialRules.EnsureSessionAsync(
            materials, request.ClassId, request.ClassSessionId, ct);
        var item = await FindAsync(request.ClassId, request.Id, ct);
        if (request.Kind is not ("File" or "Link") || request.Status is not ("Draft" or "Published"))
            throw new ClassRuleException("invalid_material", "Invalid material type or status.");

        if (request.Kind == "Link")
        {
            ClassroomMaterialRules.ValidateEditLink(request.ExternalUrl);
            item.Kind = "Link";
            item.ObjectKey = null;
            item.FileName = null;
            item.ContentType = null;
            item.SizeBytes = null;
            item.ExternalUrl = request.ExternalUrl;
        }
        else if (request.ObjectKey is not null)
        {
            ClassroomMaterialRules.ValidateMaterial(
                request.ClassId, request.Title, request.Description, request.Kind,
                request.ObjectKey, request.FileName, request.ContentType,
                request.SizeBytes, null, request.Status);
            item.Kind = "File";
            item.ObjectKey = request.ObjectKey;
            item.FileName = request.FileName;
            item.ContentType = request.ContentType;
            item.SizeBytes = request.SizeBytes;
            item.ExternalUrl = null;
        }
        else if (item.Kind != "File")
            throw new ClassRuleException("invalid_material_file",
                "Choose a file when changing a link to a file.");

        item.Status = request.Status;
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.ClassSessionId = request.ClassSessionId;
        item.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialRules.ToDto(item);
    }

    public async Task Handle(DeleteClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            materials, request.ClassId, request.Actor, manage: true, ct);
        var item = await FindAsync(request.ClassId, request.Id, ct);
        if (item.ObjectKey is not null)
            await storage.DeleteAsync(item.ObjectKey, ct);
        materials.Remove(item);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<ClassroomMaterial> FindAsync(Guid classId, Guid id, CancellationToken ct) =>
        await materials.GetAsync(classId, id, ct) ?? throw ClassRuleException.NotFound();

    private static void ValidateRequest(CreateClassroomMaterialCommand request) =>
        ClassroomMaterialRules.ValidateMaterial(
            request.ClassId, request.Title, request.Description, request.Kind,
            request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes,
            request.ExternalUrl, request.Status);

    private static void ValidateRequest(UpdateClassroomMaterialCommand request) =>
        ClassroomMaterialRules.ValidateMaterial(
            request.ClassId, request.Title, request.Description, request.Kind,
            request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes,
            request.ExternalUrl, request.Status);
}
