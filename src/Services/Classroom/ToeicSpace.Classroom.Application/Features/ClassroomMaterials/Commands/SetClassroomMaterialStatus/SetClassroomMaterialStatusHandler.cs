using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.SetClassroomMaterialStatus;

public sealed class SetClassroomMaterialStatusHandler(
    ClassAccessService access,
    IClassroomMaterialRepository materials,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetClassroomMaterialStatusCommand, ClassroomMaterialDto>
{
    public async Task<ClassroomMaterialDto> Handle(
        SetClassroomMaterialStatusCommand request, CancellationToken ct)
    {
        await ClassroomMaterialRules.EnsureClassAccessAsync(
            access, materials, request.ClassId, request.Actor, manage: true, ct);
        if (request.Status is not ("Draft" or "Published"))
            throw new ClassRuleException("invalid_material_status", "Status must be Draft or Published.");
        var item = await ClassroomMaterialRules.FindAsync(materials, request.ClassId, request.Id, ct);
        item.PublisherId = request.Actor.UserId;
        item.Status = request.Status;
        item.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ClassroomMaterialDto.From(item);
    }
}
