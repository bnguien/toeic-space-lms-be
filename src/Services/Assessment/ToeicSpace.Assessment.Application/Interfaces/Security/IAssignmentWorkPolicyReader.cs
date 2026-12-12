namespace ToeicSpace.Assessment.Application.Interfaces.Security;

public interface IAssignmentWorkPolicyReader
{
    Task<AssignmentWorkPolicy> GetAsync(Guid assignmentId, CancellationToken ct);
}

public sealed record AssignmentWorkPolicy(DateTime? CloseAt, bool IsOpen);
