using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentFeedback;

public sealed class SaveAssignmentFeedbackHandler(AssignmentGradingService grading) : IRequestHandler<SaveAssignmentFeedbackCommand, AssignmentFeedbackDto?>
{
    public Task<AssignmentFeedbackDto?> Handle(SaveAssignmentFeedbackCommand request, CancellationToken ct) =>
        grading.SaveAssessmentFeedbackAsync(request.ClassId, request.AssignmentId, request.StudentId, request.Actor, request.IsAdmin, request.Text, ct);
}
