using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentAttemptStatus;

public sealed class GetAssignmentAttemptStatusHandler(StudentAssignmentAccess access, IAssessmentAssignmentAttemptsClient attempts)
    : IRequestHandler<GetAssignmentAttemptStatusQuery, AssignmentAttemptStatusDto>
{
    public async Task<AssignmentAttemptStatusDto> Handle(GetAssignmentAttemptStatusQuery request, CancellationToken ct)
    {
        var (assignment, isOpen) = await access.GetAsync(request.StudentId, request.ClassId, request.AssignmentId, ct);
        if (assignment.Kind == ToeicSpace.Classroom.Domain.Enums.AssignmentKind.FileAssignment)
            throw new ClassRuleException("assignment_requires_file_submission", "Use the file submission workflow.", 409);
        var usage = await attempts.GetUsageAsync(assignment.Id, request.StudentId, ct);
        int? remaining = assignment.MaxAttempts is { } limit ? Math.Max(0, limit - usage.UsedAttempts) : null;
        return new(assignment.MaxAttempts, usage.UsedAttempts, remaining, usage.ActiveAttemptId,
            isOpen && usage.ActiveAttemptId is not null, isOpen && usage.ActiveAttemptId is null && remaining is not 0);
    }
}
