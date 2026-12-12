using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentFeedback;

public sealed record SaveAssignmentFeedbackCommand(Guid ClassId, Guid AssignmentId, Guid StudentId,
    Guid Actor, bool IsAdmin, string? Text) : IRequest<AssignmentFeedbackDto?>;
