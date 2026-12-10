using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;

public sealed record GetMyClassResultsQuery(
    Guid ClassId,
    Guid StudentId) : IRequest<StudentProgressDto>;
