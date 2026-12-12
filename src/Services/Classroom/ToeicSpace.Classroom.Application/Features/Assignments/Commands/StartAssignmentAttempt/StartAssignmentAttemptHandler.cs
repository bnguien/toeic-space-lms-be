using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.StartAssignmentAttempt;

public sealed class StartAssignmentAttemptHandler(StudentAssignmentAccess access, IAssessmentAssignmentAttemptsClient attempts)
    : IRequestHandler<StartAssignmentAttemptCommand, Guid>
{
    public async Task<Guid> Handle(StartAssignmentAttemptCommand request, CancellationToken ct)
    {
        var (assignment, isOpen) = await access.GetAsync(request.StudentId, request.ClassId, request.AssignmentId, ct);
        if (assignment.Kind == ToeicSpace.Classroom.Domain.Enums.AssignmentKind.FileAssignment)
            throw new ClassRuleException("assignment_requires_file_submission", "Use the file submission workflow.", 409);
        access.EnsureNotClosed(assignment);
        if (!isOpen)
            throw new ClassRuleException("assignment_not_open", "This assignment is not open yet.", 409);

        return await attempts.StartAsync(assignment, request.StudentId, ct);
    }
}
