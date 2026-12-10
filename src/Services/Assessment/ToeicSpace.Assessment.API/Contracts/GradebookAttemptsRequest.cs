using ToeicSpace.Assessment.Application.DTOs.Gradebook;

namespace ToeicSpace.Assessment.API.Contracts;

public sealed record GradebookAttemptsRequest(
    Guid[] UserIds,
    GradebookSourceRef[] Sources,
    DateTime? From,
    DateTime? To);
