using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetStudentProgress;

public sealed record GetStudentProgressQuery(
    Guid ClassId,
    Guid StudentId,
    Guid Actor,
    string Role) : IRequest<StudentProgressDto>;
