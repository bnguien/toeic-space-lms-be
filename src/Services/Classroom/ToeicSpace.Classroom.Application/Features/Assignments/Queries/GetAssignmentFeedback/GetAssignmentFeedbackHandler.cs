using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFeedback;

public sealed class GetAssignmentFeedbackHandler(AssignmentGradingService grading) : IRequestHandler<GetAssignmentFeedbackQuery, AssignmentFeedbackDto?>
{
    public Task<AssignmentFeedbackDto?> Handle(GetAssignmentFeedbackQuery request, CancellationToken ct) =>
        grading.ReadAssessmentFeedbackAsync(request.ClassId, request.AssignmentId, request.StudentId, request.Actor, request.Staff, request.IsAdmin, ct);
}
