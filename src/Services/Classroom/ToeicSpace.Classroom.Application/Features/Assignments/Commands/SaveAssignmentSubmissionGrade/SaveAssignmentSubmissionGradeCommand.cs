using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentSubmissionGrade;

public sealed record SaveAssignmentSubmissionGradeCommand(Guid ClassId, Guid AssignmentId, Guid StudentId, Guid SubmissionId,
    Guid Actor, bool IsAdmin, decimal Score, string? Feedback, bool SelectEffective, bool UpdateFeedback = true) : IRequest<SavedAssignmentGradeDto>;
