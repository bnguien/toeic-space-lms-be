using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Services;

public sealed class StudentAssignmentAccess(ClassAccessService access, IClassRepository classes,
    IClassAssignmentRepository assignments, TimeProvider clock)
{
    public void EnsureNotClosed(ClassAssignment assignment)
    {
        if (assignment.IsClosedAt(clock.GetUtcNow().UtcDateTime))
            throw new ClassRuleException("assignment_closed", "This assignment is closed.", 409);
    }

    public async Task<(ClassAssignment Assignment, bool IsOpen)> GetAsync(
        Guid studentId, Guid classId, Guid assignmentId, CancellationToken ct)
    {
        await access.EnsureStudentAsync(classId, studentId, ct);
        var assignment = await assignments.GetAsync(classId, assignmentId, false, ct);
        if (assignment is null || assignment.Status != AssignmentStatus.Published)
            throw ClassRuleException.AssignmentNotFound();

        var classroom = await classes.GetByIdAsync(classId, false, ct) ?? throw ClassRuleException.NotFound();
        return (assignment, classroom.Status == ClassStatus.Active && assignment.IsOpenAt(clock.GetUtcNow().UtcDateTime));
    }
}
