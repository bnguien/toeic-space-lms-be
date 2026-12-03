using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignments;

public sealed record GetClassAssignmentsQuery(Guid ClassId, Guid ActorId, bool IsAdmin)
    : IRequest<IReadOnlyList<ClassAssignmentDto>>;
