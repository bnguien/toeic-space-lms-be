using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.DTOs.Classes;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Classes.Commands.UpdateClassInfo;

public sealed class UpdateClassInfoHandler(
    ClassAccessService access,
    IClassRepository classes,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<UpdateClassInfoHandler> logger) : IRequestHandler<UpdateClassInfoCommand, ClassDetailDto>
{
    public async Task<ClassDetailDto> Handle(UpdateClassInfoCommand request, CancellationToken ct)
    {
        await access.EnsureStaffAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var entity = await classes.GetByIdAsync(request.ClassId, false, ct) ?? throw ClassRuleException.NotFound();
        if (!entity.CanEditInfo()) throw ClassRuleException.InvalidState();

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        Class.ValidateMetadata(entity.Code, request.Name, description, entity.StartDate, entity.EndDate);
        entity.Name = request.Name.Trim();
        entity.Description = description;
        entity.Touch(request.ActorId, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Class {ClassId} info updated by {ActorId}; version {Version}",
            entity.Id, request.ActorId, entity.Version);
        return entity.Detail();
    }
}
