using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.EditClassroomMaterial;

public sealed class EditClassroomMaterialHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IUnitOfWork unitOfWork)
    : IRequestHandler<EditClassroomMaterialCommand, ClassroomMaterialDto>
{
    public async Task<ClassroomMaterialDto> Handle(
        EditClassroomMaterialCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: true, ct);
        ClassroomMaterialRules.ValidateEdit(request.Title, request.Description);
        await ClassroomMaterialRules.EnsureSessionAsync(
            materials, request.ClassId, request.ClassSessionId, ct);
        var item = await ClassroomMaterialRules.FindAsync(materials, request.ClassId, request.Id, ct);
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

        item.PublisherId = request.Actor.UserId;
        item.Status = request.Status;
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.ClassSessionId = request.ClassSessionId;
        item.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialDto.From(item);
    }
}
