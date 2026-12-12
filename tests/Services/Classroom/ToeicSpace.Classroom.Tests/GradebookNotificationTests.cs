using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetGradebookPublication;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Services.Gradebook;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class GradebookNotificationTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }

    private sealed class FakeAssignments(params ClassAssignmentRef[] items) : IClassAssignmentSource
    {
        public Task<IReadOnlyList<ClassAssignmentRef>> GetAssignmentsAsync(Guid classId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClassAssignmentRef>>([.. items.Where(a => a.ClassId == classId)]);
    }

    private sealed class FakeAssessment(params AssessmentAttempt[] attempts) : IAssessmentResultsClient
    {
        public List<Guid[]> Calls { get; } = [];
        public bool Fail { get; set; }

        public Task<IReadOnlyList<AssessmentAttempt>> GetAttemptsAsync(IReadOnlyCollection<Guid> userIds,
            IReadOnlyCollection<GradebookSourceRef> sources, CancellationToken ct)
        {
            if (Fail) throw new ClassRuleException("assessment_unavailable", "down", 503);
            Calls.Add([.. userIds]);
            return Task.FromResult<IReadOnlyList<AssessmentAttempt>>([.. attempts.Where(a => userIds.Contains(a.UserId))]);
        }
    }

    private static ClassroomDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Publish_and_unpublish_emit_outbox_events_to_active_students_only_and_are_idempotent()
    {
        await using var db = CreateDb();
        var cls = new Class { Code = "N1", Name = "TOEIC 650", Status = ClassStatus.Active };
        var teacher = Guid.NewGuid();
        var active1 = Guid.NewGuid();
        var active2 = Guid.NewGuid();
        var withdrawn = Guid.NewGuid();
        var testId = Guid.NewGuid();
        var assignment = new ClassAssignmentRef(Guid.NewGuid(), cls.Id, "Mock Test 1", AssignmentKind.Test,
            testId, Now.AddDays(-10), Now.AddDays(5), RequiresPublication: true);

        db.Classes.Add(cls);
        db.ClassInstructors.Add(new() { ClassId = cls.Id, TeacherId = teacher });
        db.ClassEnrollments.AddRange(
            new ClassEnrollment { ClassId = cls.Id, StudentId = active1, Status = EnrollmentStatus.Active },
            new ClassEnrollment { ClassId = cls.Id, StudentId = active2, Status = EnrollmentStatus.Active },
            new ClassEnrollment { ClassId = cls.Id, StudentId = withdrawn, Status = EnrollmentStatus.Withdrawn, WithdrawnAt = Now.AddDays(-1) });
        await db.SaveChangesAsync();
        db.Set<LmsOutboxMessage>().RemoveRange(db.Set<LmsOutboxMessage>());
        await db.SaveChangesAsync();

        var clock = new FixedClock();
        var handler = new SetGradebookPublicationHandler(
            new GradebookDataReader(db),
            new GradebookPublicationRepository(db, clock),
            new FakeAssignments(assignment));

        await handler.Handle(new SetGradebookPublicationCommand(cls.Id, assignment.AssignmentId, teacher, "Teacher", Published: true), default);
        await handler.Handle(new SetGradebookPublicationCommand(cls.Id, assignment.AssignmentId, teacher, "Teacher", Published: true), default);

        var publishedOutbox = await db.Set<LmsOutboxMessage>().AsNoTracking().ToListAsync();
        var pubMsg = JsonSerializer.Deserialize<LmsActivityIntegrationEvent>(Assert.Single(publishedOutbox).Payload)!;
        Assert.Equal(LmsActivity.GradePublished, pubMsg.Activity);
        Assert.Equal(cls.Id, pubMsg.RelatedEntityId);
        Assert.Equal(new[] { active1, active2 }.Order(), pubMsg.RecipientIds.Order());
        Assert.DoesNotContain(teacher, pubMsg.RecipientIds);
        Assert.DoesNotContain(withdrawn, pubMsg.RecipientIds);
        Assert.Contains("TOEIC 650", pubMsg.Detail);
        Assert.Contains("Mock Test 1", pubMsg.Detail);
        Assert.DoesNotContain("990", pubMsg.Detail);

        await handler.Handle(new SetGradebookPublicationCommand(cls.Id, assignment.AssignmentId, teacher, "Teacher", Published: false), default);
        await handler.Handle(new SetGradebookPublicationCommand(cls.Id, assignment.AssignmentId, teacher, "Teacher", Published: false), default);

        var allOutbox = await db.Set<LmsOutboxMessage>().AsNoTracking().OrderBy(x => x.OccurredOn).ToListAsync();
        Assert.Equal(2, allOutbox.Count);
        var unpubMsg = JsonSerializer.Deserialize<LmsActivityIntegrationEvent>(allOutbox[1].Payload)!;
        Assert.Equal(LmsActivity.GradeUnpublished, unpubMsg.Activity);
        Assert.Equal(cls.Id, unpubMsg.RelatedEntityId);
        Assert.Equal(new[] { active1, active2 }.Order(), unpubMsg.RecipientIds.Order());
        Assert.Contains("Mock Test 1", unpubMsg.Detail);
    }

    [Fact]
    public async Task Overdue_reminder_job_notifies_only_incomplete_active_students_once_and_skips_on_503()
    {
        await using var db = CreateDb();
        var activeCls = new Class { Code = "A1", Name = "Active Class", Status = ClassStatus.Active };
        var completedCls = new Class { Code = "C1", Name = "Completed Class", Status = ClassStatus.Completed };
        var doneStudent = Guid.NewGuid();
        var todoStudent = Guid.NewGuid();
        var withdrawnStudent = Guid.NewGuid();
        var completedClassStudent = Guid.NewGuid();
        var overdueSetId = Guid.NewGuid();
        var futureSetId = Guid.NewGuid();

        var overdueAssignment = new ClassAssignmentRef(Guid.NewGuid(), activeCls.Id, "Homework Overdue",
            AssignmentKind.PracticeSet, overdueSetId, Now.AddDays(-14), Now.AddHours(-2), RequiresPublication: false);
        var futureAssignment = new ClassAssignmentRef(Guid.NewGuid(), activeCls.Id, "Homework Future",
            AssignmentKind.PracticeSet, futureSetId, Now.AddDays(-7), Now.AddDays(3), RequiresPublication: false);
        var completedClassOverdue = new ClassAssignmentRef(Guid.NewGuid(), completedCls.Id, "Old Homework",
            AssignmentKind.PracticeSet, overdueSetId, Now.AddDays(-14), Now.AddHours(-2), RequiresPublication: false);

        db.Classes.AddRange(activeCls, completedCls);
        db.ClassEnrollments.AddRange(
            new ClassEnrollment { ClassId = activeCls.Id, StudentId = doneStudent, Status = EnrollmentStatus.Active },
            new ClassEnrollment { ClassId = activeCls.Id, StudentId = todoStudent, Status = EnrollmentStatus.Active },
            new ClassEnrollment { ClassId = activeCls.Id, StudentId = withdrawnStudent, Status = EnrollmentStatus.Withdrawn, WithdrawnAt = Now.AddDays(-1) },
            new ClassEnrollment { ClassId = completedCls.Id, StudentId = completedClassStudent, Status = EnrollmentStatus.Active });
        await db.SaveChangesAsync();
        db.Set<LmsOutboxMessage>().RemoveRange(db.Set<LmsOutboxMessage>());
        await db.SaveChangesAsync();

        var doneAttempt = new AssessmentAttempt(Guid.NewGuid(), doneStudent, null, overdueSetId, "Practice", "HW",
            Now.AddDays(-3), Now.AddDays(-3).AddMinutes(10), 600, 0, 0, 0, 8, 10, overdueAssignment.AssignmentId, "Completed");
        var assessment = new FakeAssessment(doneAttempt);
        var job = new OverdueAssignmentReminderJob(db,
            new FakeAssignments(overdueAssignment, futureAssignment, completedClassOverdue),
            assessment, new FixedClock(), NullLogger<OverdueAssignmentReminderJob>.Instance);

        var firstCount = await job.ScanAsync(default);
        Assert.Equal(1, firstCount);
        Assert.Single(assessment.Calls);

        var reminder = Assert.Single(await db.GradebookReminders.AsNoTracking().ToListAsync());
        Assert.Equal(activeCls.Id, reminder.ClassId);
        Assert.Equal(overdueAssignment.AssignmentId, reminder.AssignmentId);
        Assert.Equal(todoStudent, reminder.StudentId);

        var outboxRow = Assert.Single(await db.Set<LmsOutboxMessage>().AsNoTracking().ToListAsync());
        var msg = JsonSerializer.Deserialize<LmsActivityIntegrationEvent>(outboxRow.Payload)!;
        Assert.Equal(LmsActivity.AssignmentOverdue, msg.Activity);
        Assert.Equal([todoStudent], msg.RecipientIds);
        Assert.Equal(activeCls.Id, msg.RelatedEntityId);
        Assert.Contains("Active Class", msg.Detail);
        Assert.Contains("Homework Overdue", msg.Detail);
        Assert.DoesNotContain("8", msg.Detail);

        // Second run is idempotent: todoStudent is already reminded and excluded from the Assessment query.
        var secondCount = await job.ScanAsync(default);
        Assert.Equal(0, secondCount);
        Assert.Equal(2, assessment.Calls.Count);
        Assert.Equal([doneStudent], assessment.Calls[1]);
        Assert.Single(await db.Set<LmsOutboxMessage>().AsNoTracking().ToListAsync());

        // When Assessment returns 503, no reminders are recorded so the student will still be notified later.
        await using var failDb = CreateDb();
        var failCls = new Class { Code = "F1", Name = "Fail Class", Status = ClassStatus.Active };
        var failStudent = Guid.NewGuid();
        var failAssignment = new ClassAssignmentRef(Guid.NewGuid(), failCls.Id, "Overdue Fail",
            AssignmentKind.PracticeSet, overdueSetId, Now.AddDays(-14), Now.AddHours(-2), RequiresPublication: false);
        failDb.Classes.Add(failCls);
        failDb.ClassEnrollments.Add(new ClassEnrollment { ClassId = failCls.Id, StudentId = failStudent, Status = EnrollmentStatus.Active });
        await failDb.SaveChangesAsync();
        failDb.Set<LmsOutboxMessage>().RemoveRange(failDb.Set<LmsOutboxMessage>());
        await failDb.SaveChangesAsync();

        var failJob = new OverdueAssignmentReminderJob(failDb, new FakeAssignments(failAssignment),
            new FakeAssessment { Fail = true }, new FixedClock(), NullLogger<OverdueAssignmentReminderJob>.Instance);
        Assert.Equal(0, await failJob.ScanAsync(default));
        Assert.Empty(await failDb.GradebookReminders.AsNoTracking().ToListAsync());
        Assert.Empty(await failDb.Set<LmsOutboxMessage>().AsNoTracking().ToListAsync());
    }
}
