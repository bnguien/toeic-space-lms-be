using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetClassGradebook;

public sealed record GetClassGradebookQuery(
    Guid ClassId,
    Guid Actor,
    string Role,
    GradebookQueryOptions Options) : IRequest<GradebookDto>;
