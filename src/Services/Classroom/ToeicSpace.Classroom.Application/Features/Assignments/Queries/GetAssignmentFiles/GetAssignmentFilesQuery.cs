using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFiles;

public sealed record GetAssignmentFilesQuery(Guid ClassId, Guid AssignmentId, Guid Actor, bool Staff, bool Admin) : IRequest<IReadOnlyList<AssignmentFileDto>>;
