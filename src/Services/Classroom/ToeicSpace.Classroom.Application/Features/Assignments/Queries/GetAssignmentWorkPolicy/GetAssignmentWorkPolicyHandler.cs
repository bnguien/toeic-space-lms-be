using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentWorkPolicy;

public sealed class GetAssignmentWorkPolicyHandler(IClassAssignmentRepository assignments, IClassRepository classes,
    TimeProvider clock) : IRequestHandler<GetAssignmentWorkPolicyQuery, AssignmentWorkPolicyDto>
{
    public async Task<AssignmentWorkPolicyDto> Handle(GetAssignmentWorkPolicyQuery request, CancellationToken ct)
    {
        var assignment = await assignments.FindByIdAsync(request.AssignmentId, ct);
        if (assignment is null || assignment.Kind == AssignmentKind.FileAssignment)
            throw ClassRuleException.AssignmentNotFound();

        var classroom = await classes.GetByIdAsync(assignment.ClassId, false, ct);
        return new(assignment.CloseAt is { } close ? DateTime.SpecifyKind(close, DateTimeKind.Utc) : null,
            classroom?.Status == ClassStatus.Active && assignment.IsOpenAt(clock.GetUtcNow().UtcDateTime));
    }
}
