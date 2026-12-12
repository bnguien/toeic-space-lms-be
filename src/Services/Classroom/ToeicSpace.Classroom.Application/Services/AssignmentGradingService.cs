using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Services;

public sealed class AssignmentGradingService(ClassAccessService classes, StudentAssignmentAccess studentAccess,
    IClassAssignmentRepository assignments, IAssignmentWorkRepository work, IGradebookDataReader grades,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<SavedAssignmentGradeDto> SaveGradeAsync(Guid classId, Guid assignmentId, Guid studentId,
        Guid submissionId, Guid actor, bool isAdmin, decimal score, string? feedback, bool selectEffective, bool updateFeedback, CancellationToken ct)
    {
        await classes.EnsureStaffAsync(classId, actor, isAdmin, ct);
        var assignment = await FindAsync(classId, assignmentId, ct);
        if (assignment.Kind != AssignmentKind.FileAssignment)
            throw new ClassRuleException("assignment_requires_assessment", "Only file assignments support manual scores.", 409);

        var max = assignment.MaxScore ?? 100m;
        if (score < 0 || score > max || decimal.Round(score, 2) != score)
            throw new ClassRuleException("invalid_assignment_score", $"Score must be between 0 and {max}, with at most two decimal places.");

        var submission = await work.FindSubmissionAsync(assignmentId, studentId, submissionId, ct)
            ?? throw new ClassRuleException("submission_not_found", "Submission not found.", 404);
        var result = await work.FindResultAsync(assignmentId, studentId, true, ct);
        var published = await IsPublishedAsync(classId, assignmentId, ct);
        if (published && (selectEffective || result?.EffectiveSubmissionId == submissionId))
            throw Published();

        var text = updateFeedback ? NormalizeFeedback(feedback) : submission.Feedback;
        var now = clock.GetUtcNow().UtcDateTime;
        if (submission.Score != score)
        {
            submission.Score = score;
            submission.GradedBy = actor;
            submission.GradedAt = now;
        }
        if (submission.Feedback != text)
        {
            submission.Feedback = text;
            submission.FeedbackBy = text is null ? null : actor;
            submission.FeedbackAt = text is null ? null : now;
        }
        if (selectEffective)
        {
            if (result is null)
            {
                result = new AssignmentStudentResult { AssignmentId = assignmentId, StudentId = studentId };
                work.AddResult(result);
            }
            result.EffectiveSubmissionId = submissionId;
        }

        // Coordinate grade, effective-selection, publication and max-score changes on the assignment revision.
        assignment.Revision = Guid.NewGuid();
        await unitOfWork.SaveChangesAsync(ct);
        return new(AssignmentWorkService.VersionDto(submission) with { Grade = GradeDto(submission) },
            result?.EffectiveSubmissionId, max, published);
    }

    public async Task<AssignmentFeedbackDto?> SaveAssessmentFeedbackAsync(Guid classId, Guid assignmentId,
        Guid studentId, Guid actor, bool isAdmin, string? feedback, CancellationToken ct)
    {
        await classes.EnsureStaffAsync(classId, actor, isAdmin, ct);
        var assignment = await FindAsync(classId, assignmentId, ct);
        EnsureAssessment(assignment);
        if (!await grades.HasEnrollmentAsync(classId, studentId, ct)) throw ClassRuleException.NotFound();
        if (assignment.Kind == AssignmentKind.Test && await IsPublishedAsync(classId, assignmentId, ct))
            throw Published();

        var text = NormalizeFeedback(feedback);
        var result = await work.FindResultAsync(assignmentId, studentId, true, ct);
        if (result?.Feedback == text) return FeedbackDto(result?.Feedback, result?.FeedbackBy, result?.FeedbackAt);

        if (result is null)
        {
            result = new AssignmentStudentResult { AssignmentId = assignmentId, StudentId = studentId };
            work.AddResult(result);
        }
        result.Feedback = text;
        result.FeedbackBy = text is null ? null : actor;
        result.FeedbackAt = text is null ? null : clock.GetUtcNow().UtcDateTime;
        assignment.Revision = Guid.NewGuid();
        await unitOfWork.SaveChangesAsync(ct);
        return FeedbackDto(result.Feedback, result.FeedbackBy, result.FeedbackAt);
    }

    public async Task<AssignmentFeedbackDto?> ReadAssessmentFeedbackAsync(Guid classId, Guid assignmentId,
        Guid studentId, Guid actor, bool staff, bool isAdmin, CancellationToken ct)
    {
        AssignmentStudentResult? result;
        if (staff)
        {
            await classes.EnsureStaffAsync(classId, actor, isAdmin, ct);
            EnsureAssessment(await FindAsync(classId, assignmentId, ct, tracking: false));
            result = await work.FindResultAsync(assignmentId, studentId, false, ct);
        }
        else
        {
            var (assignment, _) = await studentAccess.GetAsync(actor, classId, assignmentId, ct);
            EnsureAssessment(assignment);
            result = await work.FindVisibleFeedbackAsync(classId, assignmentId, actor, ct);
        }
        return FeedbackDto(result?.Feedback, result?.FeedbackBy, result?.FeedbackAt);
    }

    internal static AssignmentSubmissionGradeDto? GradeDto(AssignmentSubmission entry) =>
        entry.Score is { } score && entry.GradedBy is { } teacher && entry.GradedAt is { } at
            ? new(score, teacher, DateTime.SpecifyKind(at, DateTimeKind.Utc),
                FeedbackDto(entry.Feedback, entry.FeedbackBy, entry.FeedbackAt))
            : null;

    private static AssignmentFeedbackDto? FeedbackDto(string? text, Guid? author, DateTime? at) =>
        text is not null && author.HasValue && at.HasValue
            ? new(text, author.Value, DateTime.SpecifyKind(at.Value, DateTimeKind.Utc)) : null;

    private static string? NormalizeFeedback(string? feedback)
    {
        var text = feedback?.Trim();
        if (text?.Length > AssignmentStudentResult.FeedbackMaxLength)
            throw new ClassRuleException("invalid_assignment_feedback", "Feedback must have at most 2000 characters.");
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private async Task<ClassAssignment> FindAsync(Guid classId, Guid assignmentId, CancellationToken ct, bool tracking = true) =>
        await assignments.GetAsync(classId, assignmentId, tracking, ct) ?? throw ClassRuleException.AssignmentNotFound();

    private async Task<bool> IsPublishedAsync(Guid classId, Guid assignmentId, CancellationToken ct) =>
        (await grades.GetPublishedAssignmentIdsAsync(classId, ct)).Contains(assignmentId);

    private static void EnsureAssessment(ClassAssignment assignment)
    {
        if (assignment.Kind == AssignmentKind.FileAssignment)
            throw new ClassRuleException("assignment_requires_file_submission", "Use the submission grade endpoint for file feedback.", 409);
    }

    private static ClassRuleException Published() =>
        new("assignment_grade_published", "Unpublish the assignment grades before changing a visible result.", 409);
}
