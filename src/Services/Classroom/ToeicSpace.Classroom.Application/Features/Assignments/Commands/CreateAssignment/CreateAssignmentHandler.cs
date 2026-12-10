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

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;

public sealed class CreateAssignmentHandler(
    ClassAccessService access,
    IAssessmentCatalogClient catalog,
    IClassAssignmentRepository assignments,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<CreateAssignmentHandler> logger) : IRequestHandler<CreateAssignmentCommand, ClassAssignmentDto>
{
    public async Task<ClassAssignmentDto> Handle(CreateAssignmentCommand request, CancellationToken ct)
    {
        await access.EnsureEditableAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var availableFrom = UtcTime.Normalize(request.AvailableFrom);
        var dueAt = UtcTime.Normalize(request.DueAt);
        ClassAssignment.ValidateWindow(availableFrom, dueAt);

        var source = request.Kind == AssignmentKind.Test
            ? await catalog.GetPublishedSourceAsync(request.Kind, request.SourceId, ct)
              ?? throw AssignmentSource.Unavailable()
            : await catalog.DrawPracticeSetAsync(request.Title.Trim(), request.Practice!,
                await AssignmentSource.UsedPracticeSetsAsync(assignments, request.ClassId, ct), ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var entity = new ClassAssignment
        {
            ClassId = request.ClassId,
            Title = request.Title.Trim(),
            Instructions = string.IsNullOrWhiteSpace(request.Instructions) ? null : request.Instructions.Trim(),
            AvailableFrom = availableFrom,
            DueAt = dueAt,
            CreatedAt = now,
            CreatedBy = request.ActorId
        };
        AssignmentSource.Apply(entity, source);
        entity.SetStatus(request.Status, now);
        entity.Touch(request.ActorId, now);

        assignments.Add(entity);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Assignment {AssignmentId} created in class {ClassId} by {ActorId}",
            entity.Id, entity.ClassId, request.ActorId);
        return entity.ToDto();
    }
}
