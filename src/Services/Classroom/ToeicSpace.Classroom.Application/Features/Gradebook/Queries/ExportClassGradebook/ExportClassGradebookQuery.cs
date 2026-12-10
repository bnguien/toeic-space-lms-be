using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportClassGradebook;

public sealed record ExportClassGradebookQuery(
    Guid ClassId,
    Guid Actor,
    string Role,
    GradebookQueryOptions Options) : IRequest<byte[]>;
