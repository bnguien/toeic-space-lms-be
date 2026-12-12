using ToeicSpace.Assessment.Application.DTOs.Attempts;

namespace ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetAssignmentAttemptUsage;

public sealed record GetAssignmentAttemptUsageQuery(Guid AssignmentId, Guid StudentId)
    : IRequest<AssignmentAttemptUsageDto>;
