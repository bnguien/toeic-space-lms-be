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
    IAssignmentWorkRepository work,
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
        var closeAt = request.HasCloseAt ? UtcTime.Normalize(request.CloseAt) : entity.CloseAt;
        ClassAssignment.ValidateWindow(availableFrom, dueAt, closeAt);
        if (request.Kind == AssignmentKind.FileAssignment && request.SourceId is not null)
            throw new ToeicSpace.Classroom.Domain.Exceptions.ClassRuleException("assignment_source_invalid",
                "A file assignment does not use an assessment source.");

        var sourceChanged = request.Kind != entity.Kind || request.SourceId != entity.SourceId;
        if (sourceChanged)
        {
            // Students may already have attempts on the published source.
            if (entity.PublishedAt is not null || entity.Status == AssignmentStatus.Published)
                throw new ClassRuleException("assignment_source_locked",
                    "Give a new assignment to change the source of a previously published assignment.", 409);
            if (request.Kind == AssignmentKind.PracticeSet)
                throw new ClassRuleException("practice_redraw_required",
                    "Practice questions are drawn when the assignment is given. Give a new assignment instead.", 409);
            if (request.Kind == AssignmentKind.FileAssignment)
            {
                entity.Kind = request.Kind;
                entity.SourceId = null;
                entity.SourceTitle = string.Empty;
                entity.QuestionCount = 0;
                entity.DurationMinutes = 0;
            }
            else
            {
                var source = await catalog.GetPublishedSourceAsync(request.Kind, request.SourceId!.Value, ct)
                    ?? throw ClassRuleException.AssignmentSourceUnavailable();
                entity.ApplyAssessmentSource(source);
            }
        }

        entity.Title = request.Title.Trim();
        entity.Instructions = string.IsNullOrWhiteSpace(request.Instructions) ? null : request.Instructions.Trim();
        entity.AvailableFrom = availableFrom;
        entity.DueAt = dueAt;
        entity.CloseAt = closeAt;
        if (entity.Kind == AssignmentKind.FileAssignment && request.MaxScore is { } requestedMax &&
            requestedMax != (entity.MaxScore ?? 100m) && await work.HasGradesAsync(entity.Id, ct))
            throw new ClassRuleException("assignment_max_score_locked", "The maximum score cannot change after grading.", 409);
        entity.MaxScore = entity.Kind == AssignmentKind.FileAssignment ? request.MaxScore ?? entity.MaxScore ?? 100 : null;
        if (request.HasMaxAttempts) entity.MaxAttempts = request.MaxAttempts;
        entity.Touch(request.ActorId, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Assignment {AssignmentId} updated by {ActorId}", entity.Id, request.ActorId);
        return entity.ToDto();
    }
}
