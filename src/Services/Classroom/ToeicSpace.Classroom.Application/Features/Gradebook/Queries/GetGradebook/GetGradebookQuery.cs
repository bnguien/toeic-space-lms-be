using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetGradebook;

public sealed record GetGradebookQuery(
    Guid ClassId,
    Guid Actor,
    string Role,
    GradebookQueryOptions Options) : IRequest<GradebookDto>;
