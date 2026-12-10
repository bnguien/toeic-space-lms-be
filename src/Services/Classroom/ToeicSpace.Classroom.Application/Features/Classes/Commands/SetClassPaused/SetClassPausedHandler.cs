using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.DTOs.Classes;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Classes.Commands.SetClassPaused;

public sealed class SetClassPausedHandler(
    ClassAccessService access,
    IClassRepository classes,
    ClassActivationService activation,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<SetClassPausedHandler> logger) : IRequestHandler<SetClassPausedCommand, ClassDetailDto>
{
    public async Task<ClassDetailDto> Handle(SetClassPausedCommand request, CancellationToken ct)
    {
        await access.EnsureStaffAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var entity = await classes.GetByIdAsync(request.ClassId, false, ct) ?? throw ClassRuleException.NotFound();
        var (from, to) = request.Paused
            ? (ClassStatus.Active, ClassStatus.Paused)
            : (ClassStatus.Paused, ClassStatus.Active);
        if (entity.Status != from)
            throw new ClassRuleException("invalid_transition",
                request.Paused ? "Only an active class can be paused." : "Only a paused class can be resumed.", 409);
        // Resuming re-checks what activation needs (dates, an eligible teacher).
        if (to == ClassStatus.Active) await activation.EnsureCanActivateAsync(entity, ct);

        entity.Status = to;
        entity.Touch(request.ActorId, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Class {ClassId} {Action} by {ActorId}", entity.Id,
            request.Paused ? "paused" : "resumed", request.ActorId);
        return entity.Detail();
    }
}
