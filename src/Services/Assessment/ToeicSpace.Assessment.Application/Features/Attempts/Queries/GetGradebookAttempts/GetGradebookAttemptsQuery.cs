using ToeicSpace.Assessment.Application.DTOs.Gradebook;

namespace ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetGradebookAttempts;

public sealed record GetGradebookAttemptsQuery(
    Guid[] UserIds,
    GradebookSourceRef[] Sources,
    DateTime? From,
    DateTime? To) : IRequest<IReadOnlyList<GradebookAttemptDto>>;
