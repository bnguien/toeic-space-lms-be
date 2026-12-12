using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentSubmissionGrade;

public sealed class SaveAssignmentSubmissionGradeHandler(AssignmentGradingService grading) : IRequestHandler<SaveAssignmentSubmissionGradeCommand, SavedAssignmentGradeDto>
{
    public Task<SavedAssignmentGradeDto> Handle(SaveAssignmentSubmissionGradeCommand request, CancellationToken ct) =>
        grading.SaveGradeAsync(request.ClassId, request.AssignmentId, request.StudentId, request.SubmissionId,
            request.Actor, request.IsAdmin, request.Score, request.Feedback, request.SelectEffective, request.UpdateFeedback, ct);
}
