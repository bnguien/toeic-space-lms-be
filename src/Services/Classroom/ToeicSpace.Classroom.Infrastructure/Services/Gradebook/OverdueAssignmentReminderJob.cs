using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

/// <summary>
/// Scans active classes for overdue assignments and queues a single <see cref="LmsActivity.AssignmentOverdue"/>
/// notification per student and assignment, omitting all score data.
/// </summary>
public sealed class OverdueAssignmentReminderJob(
    ClassroomDbContext db,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    TimeProvider clock,
    ILogger<OverdueAssignmentReminderJob> logger)
{
    public async Task<int> ScanAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var classes = await db.Classes.AsNoTracking()
            .Where(x => x.Status == ClassStatus.Active)
            .OrderBy(x => x.Id)
            .Take(GradebookQueryOptions.ReportMaxClasses)
            .Select(x => new { x.Id, x.Name })
            .ToListAsync(ct);

        var totalReminded = 0;
        foreach (var cls in classes)
        {
            var assignments = await assignmentSource.GetAssignmentsAsync(cls.Id, ct);
            var overdue = assignments.Where(a => a.DueAt is { } due && due < now && (a.CloseAt == null || a.CloseAt > now)).ToList();
            if (overdue.Count == 0) continue;

            var activeStudents = await db.ClassEnrollments.AsNoTracking()
                .Where(e => e.ClassId == cls.Id && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null)
                .Select(e => e.StudentId)
                .Distinct()
                .ToListAsync(ct);
            if (activeStudents.Count == 0) continue;

            var overdueIds = overdue.Select(a => a.AssignmentId).ToArray();
            var alreadyReminded = (await db.GradebookReminders.AsNoTracking()
                .Where(r => r.ClassId == cls.Id && overdueIds.Contains(r.AssignmentId))
                .Select(r => new { r.AssignmentId, r.StudentId })
                .ToListAsync(ct))
                .Select(r => (r.AssignmentId, r.StudentId))
                .ToHashSet();

            var candidates = activeStudents
                .Where(studentId => overdue.Any(a => !alreadyReminded.Contains((a.AssignmentId, studentId))))
                .ToArray();
            if (candidates.Length == 0) continue;

            IReadOnlyList<AssessmentAttempt> attempts;
            try
            {
                var sources = overdue.Where(a => a.Kind != AssignmentKind.FileAssignment).Select(a => new GradebookSourceRef(a.Kind, a.SourceId, a.AssignmentId)).Distinct().ToArray();
                attempts = sources.Length == 0 ? [] : await assessment.GetAttemptsAsync(candidates, sources, ct);
            }
            catch (ClassRuleException ex) when (ex.StatusCode == 503)
            {
                logger.LogWarning(ex, "Skipping overdue reminders for class {ClassId} because Assessment is unavailable", cls.Id);
                continue;
            }

            var fileIds = overdue.Where(a => a.Kind == AssignmentKind.FileAssignment)
                .Select(a => a.AssignmentId).ToArray();
            var submitted = (await db.AssignmentSubmissions.AsNoTracking()
                .Where(s => fileIds.Contains(s.AssignmentId) && candidates.Contains(s.StudentId))
                .Select(s => new { s.AssignmentId, s.StudentId }).Distinct().ToListAsync(ct))
                .Select(s => (s.AssignmentId, s.StudentId)).ToHashSet();

            var byUser = attempts.ToLookup(a => a.UserId);
            var addedForClass = false;
            foreach (var assignment in overdue)
            {
                var recipients = activeStudents
                    .Where(studentId => !alreadyReminded.Contains((assignment.AssignmentId, studentId))
                        && !submitted.Contains((assignment.AssignmentId, studentId))
                        && GradebookCalculator.AttemptsFor(assignment, studentId, byUser[studentId]).Count == 0)
                    .ToArray();
                if (recipients.Length == 0) continue;

                foreach (var studentId in recipients)
                {
                    db.GradebookReminders.Add(new GradebookReminder
                    {
                        ClassId = cls.Id,
                        AssignmentId = assignment.AssignmentId,
                        StudentId = studentId,
                        SentAt = now
                    });
                    alreadyReminded.Add((assignment.AssignmentId, studentId));
                }

                LmsOutboxMessage.Add(db, new LmsActivityIntegrationEvent(
                    LmsActivity.AssignmentOverdue,
                    recipients,
                    cls.Id,
                    $"Lớp: {cls.Name}. Bài tập: {assignment.Title}."));
                totalReminded += recipients.Length;
                addedForClass = true;
            }

            if (addedForClass)
                await db.SaveChangesAsync(ct);
        }

        return totalReminded;
    }
}
