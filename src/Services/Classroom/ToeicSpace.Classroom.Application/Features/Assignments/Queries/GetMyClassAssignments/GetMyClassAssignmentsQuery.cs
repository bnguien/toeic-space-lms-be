using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;

public sealed record GetMyClassAssignmentsQuery(Guid StudentId, Guid ClassId) : IRequest<IReadOnlyList<StudentAssignmentDto>>;
