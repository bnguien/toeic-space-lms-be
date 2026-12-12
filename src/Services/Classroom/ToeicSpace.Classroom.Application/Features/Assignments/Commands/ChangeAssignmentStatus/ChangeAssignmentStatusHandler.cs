using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.ChangeAssignmentStatus;

public sealed class ChangeAssignmentStatusHandler(
    ClassAccessService access,
    IAssessmentCatalogClient catalog,
    IClassAssignmentRepository assignments,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<ChangeAssignmentStatusHandler> logger) : IRequestHandler<ChangeAssignmentStatusCommand, ClassAssignmentDto>
{
    public async Task<ClassAssignmentDto> Handle(ChangeAssignmentStatusCommand request, CancellationToken ct)
    {
        await access.EnsureEditableAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var entity = await assignments.GetAsync(request.ClassId, request.AssignmentId, true, ct)
            ?? throw ClassRuleException.AssignmentNotFound();
        if (entity.Status == request.Status) return entity.ToDto();

        // The source may have been archived since it was linked; never publish work students cannot open.
        if (request.Status == AssignmentStatus.Published && entity.Kind != AssignmentKind.FileAssignment &&
            await catalog.GetPublishedSourceAsync(entity.Kind, entity.SourceId!.Value, ct) is null)
            throw ClassRuleException.AssignmentSourceUnavailable();

        var now = clock.GetUtcNow().UtcDateTime;
        entity.SetStatus(request.Status, now);
        entity.Touch(request.ActorId, now);
        try { await unitOfWork.SaveChangesAsync(ct); }
        catch (ClassRuleException ex) when (request.Status == AssignmentStatus.Published &&
            ex.Code is "concurrency_conflict" or "unique_constraint")
        {
            var winner = await assignments.GetAsync(request.ClassId, request.AssignmentId, false, ct);
            if (winner?.Status != AssignmentStatus.Published) throw;
            return winner.ToDto();
        }
        logger.LogInformation("Assignment {AssignmentId} set to {Status} by {ActorId}",
            entity.Id, entity.Status, request.ActorId);
        return entity.ToDto();
    }
}
