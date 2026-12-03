using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignmentById;

public sealed record GetClassAssignmentByIdQuery(Guid ClassId, Guid AssignmentId, Guid ActorId, bool IsAdmin)
    : IRequest<ClassAssignmentDto>;
