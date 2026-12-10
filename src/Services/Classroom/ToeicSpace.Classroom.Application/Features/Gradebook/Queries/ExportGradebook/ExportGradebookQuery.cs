using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportGradebook;

public sealed record ExportGradebookQuery(
    Guid ClassId,
    Guid Actor,
    string Role,
    GradebookQueryOptions Options) : IRequest<byte[]>;
