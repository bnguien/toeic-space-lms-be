using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFeedback;

public sealed record GetAssignmentFeedbackQuery(Guid ClassId, Guid AssignmentId, Guid StudentId,
    Guid Actor, bool Staff, bool IsAdmin) : IRequest<AssignmentFeedbackDto?>;
