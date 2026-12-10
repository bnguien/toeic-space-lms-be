using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.Common.Time;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.UpdateAssignment;

public sealed class UpdateAssignmentHandler(
    ClassAccessService access,
    IAssessmentCatalogClient catalog,
    IClassAssignmentRepository assignments,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<UpdateAssignmentHandler> logger) : IRequestHandler<UpdateAssignmentCommand, ClassAssignmentDto>
{
    public async Task<ClassAssignmentDto> Handle(UpdateAssignmentCommand request, CancellationToken ct)
    {
        await access.EnsureEditableAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var entity = await assignments.GetAsync(request.ClassId, request.AssignmentId, true, ct)
            ?? throw ClassRuleException.AssignmentNotFound();
        var availableFrom = UtcTime.Normalize(request.AvailableFrom);
        var dueAt = UtcTime.Normalize(request.DueAt);
        ClassAssignment.ValidateWindow(availableFrom, dueAt);

        var sourceChanged = request.Kind != entity.Kind || request.SourceId != entity.SourceId;
        if (sourceChanged)
        {
            // Students may already have attempts on the published source.
            if (entity.Status == AssignmentStatus.Published)
                throw new ClassRuleException("assignment_source_locked",
                    "Unpublish the assignment before changing its test or practice set.", 409);
            if (request.Kind == AssignmentKind.PracticeSet)
                throw new ClassRuleException("practice_redraw_required",
                    "Practice questions are drawn when the assignment is given. Give a new assignment instead.", 409);
            var source = await catalog.GetPublishedSourceAsync(request.Kind, request.SourceId, ct)
                ?? throw AssignmentSource.Unavailable();
            AssignmentSource.Apply(entity, source);
        }

        entity.Title = request.Title.Trim();
        entity.Instructions = string.IsNullOrWhiteSpace(request.Instructions) ? null : request.Instructions.Trim();
        entity.AvailableFrom = availableFrom;
        entity.DueAt = dueAt;
        entity.Touch(request.ActorId, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Assignment {AssignmentId} updated by {ActorId}", entity.Id, request.ActorId);
        return entity.ToDto();
    }
}
