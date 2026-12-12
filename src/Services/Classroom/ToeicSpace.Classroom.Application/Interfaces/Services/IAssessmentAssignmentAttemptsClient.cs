using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

public interface IAssessmentAssignmentAttemptsClient
{
    Task<Guid> StartAsync(ClassAssignment assignment, Guid studentId, CancellationToken ct);
    Task<AssignmentAttemptUsage> GetUsageAsync(Guid assignmentId, Guid studentId, CancellationToken ct);
}

public sealed record AssignmentAttemptUsage(int UsedAttempts, Guid? ActiveAttemptId);
