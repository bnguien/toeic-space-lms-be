using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentStudentSubmissions;

public sealed record GetAssignmentStudentSubmissionsQuery(Guid ClassId, Guid AssignmentId, Guid StudentId, Guid Actor, bool Admin) : IRequest<IReadOnlyList<AssignmentSubmissionDto>>;
