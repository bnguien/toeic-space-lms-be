using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;

/// <summary>
/// Gate for taking an assignment: active enrollment, published, opened, class in progress. Late work stays allowed;
/// lateness is judged from the attempt time against <c>DueAt</c>.
/// </summary>
public sealed class GetAssignmentLaunchUrlHandler(
    ClassAccessService access,
    IClassRepository classes,
    IClassAssignmentRepository assignments,
    IPracticeAppLinks links,
    TimeProvider clock) : IRequestHandler<GetAssignmentLaunchUrlQuery, AssignmentLaunchDto>
{
    public async Task<AssignmentLaunchDto> Handle(GetAssignmentLaunchUrlQuery request, CancellationToken ct)
    {
        await access.EnsureStudentAsync(request.ClassId, request.StudentId, ct);
        var entity = await assignments.GetAsync(request.ClassId, request.AssignmentId, false, ct);
        if (entity is null || entity.Status != AssignmentStatus.Published) throw ClassRuleException.AssignmentNotFound();

        var classroom = await classes.GetByIdAsync(request.ClassId, false, ct) ?? throw ClassRuleException.NotFound();
        if (classroom.Status != ClassStatus.Active || !entity.IsOpenAt(clock.GetUtcNow().UtcDateTime))
            throw new ClassRuleException("assignment_not_open", "This assignment is not open yet.", 409);

        return new AssignmentLaunchDto(links.Launch(entity.Kind, entity.SourceId));
    }
}
