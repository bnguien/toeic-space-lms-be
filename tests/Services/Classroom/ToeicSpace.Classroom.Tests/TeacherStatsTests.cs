using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeacherClassSummaries;
using ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeachingStats;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class TeacherStatsTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private readonly Guid teacher = Guid.NewGuid();
    private readonly Guid classId = Guid.NewGuid();

    [Fact]
    public async Task Stats_count_taught_upcoming_cancelled_attendance_and_assignments_in_the_period()
    {
        await using var db = await SeedAsync();
        var handler = new GetTeachingStatsHandler(new TeacherStatsReader(db), new FixedClock());

        var all = await handler.Handle(new GetTeachingStatsQuery(teacher, null, null, null), default);
        Assert.Equal(1, all.ClassCount);
        Assert.Equal(2, all.StudentCount);
        Assert.Equal(new(3, 2, 1, 1), all.Sessions); // planned excludes the cancelled one
        Assert.Equal(180, all.MinutesTaught);
        Assert.Equal(2, all.Attendance.Present);
        Assert.Equal(1, all.Attendance.Absent);
        Assert.Equal(3, all.Attendance.Recorded);
        Assert.Equal(new(2, 2), all.Assignments); // drafts never count

        var today = await handler.Handle(new GetTeachingStatsQuery(teacher, classId, Now.Date, Now.Date.AddDays(1)), default);
        Assert.Equal(new(1, 1, 0, 0), today.Sessions);
        Assert.Equal(1, today.Attendance.Recorded);
        Assert.Equal(new(0, 0), today.Assignments);
    }

    [Fact]
    public async Task Another_teachers_class_is_forbidden_and_summaries_list_only_current_classes()
    {
        await using var db = await SeedAsync();
        var stats = new GetTeachingStatsHandler(new TeacherStatsReader(db), new FixedClock());
        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            stats.Handle(new GetTeachingStatsQuery(teacher, Guid.NewGuid(), null, null), default));
        Assert.Equal(403, error.StatusCode);

        var summaries = await new GetTeacherClassSummariesHandler(new TeacherStatsReader(db), new FixedClock())
            .Handle(new GetTeacherClassSummariesQuery(teacher), default);
        var card = Assert.Single(summaries);
        Assert.Equal((2, 3, 2, 2, 1), (card.StudentCount, card.SessionsPlanned, card.SessionsTaught,
            card.AssignmentsPublished, card.AssignmentsOpen));
        Assert.Equal(Now.AddDays(2), card.NextSessionAt);
    }

    private async Task<ClassroomDbContext> SeedAsync()
    {
        var db = new ClassroomDbContext(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options) { SuppressActivityEvents = true };
        db.Classes.Add(new Class { Id = classId, Code = "C1", Name = "TOEIC 650+", Status = ClassStatus.Active });
        // An archived class of the same teacher never counts.
        var archived = new Class { Code = "OLD", Name = "Old", Status = ClassStatus.Archived };
        db.Classes.Add(archived);
        db.ClassInstructors.AddRange(
            new ClassInstructor { ClassId = classId, TeacherId = teacher, AssignedAt = Now },
            new ClassInstructor { ClassId = archived.Id, TeacherId = teacher, AssignedAt = Now });
        db.ClassEnrollments.AddRange(
            new ClassEnrollment { ClassId = classId, StudentId = Guid.NewGuid(), EnrolledAt = Now },
            new ClassEnrollment { ClassId = classId, StudentId = Guid.NewGuid(), EnrolledAt = Now },
            new ClassEnrollment { ClassId = classId, StudentId = Guid.NewGuid(), EnrolledAt = Now,
                Status = EnrollmentStatus.Withdrawn, WithdrawnAt = Now });

        var lastWeek = Session(Now.AddDays(-7), SessionStatus.Completed);
        var thisMorning = Session(Now.AddHours(-4), SessionStatus.Scheduled); // ended, not closed: still taught
        db.ClassSessions.AddRange(lastWeek, thisMorning, Session(Now.AddDays(2), SessionStatus.Scheduled),
            Session(Now.AddDays(-3), SessionStatus.Cancelled));
        db.Set<AttendanceRecord>().AddRange(
            Attendance(lastWeek.Id, AttendanceStatus.Present), Attendance(lastWeek.Id, AttendanceStatus.Absent),
            Attendance(thisMorning.Id, AttendanceStatus.Present));

        db.ClassAssignments.AddRange(
            Assignment(Now.AddDays(-10), Now.AddDays(-5), AssignmentStatus.Published),
            Assignment(Now.AddDays(-2), Now.AddDays(5), AssignmentStatus.Published),
            Assignment(Now.AddDays(-2), null, AssignmentStatus.Draft));
        await db.SaveChangesAsync();
        return db;
    }

    private ClassSession Session(DateTime start, SessionStatus status) => new()
    {
        ClassId = classId, TeacherId = teacher, Title = "Buổi học", StartAt = start, EndAt = start.AddMinutes(90),
        Status = status
    };

    private static AttendanceRecord Attendance(Guid session, AttendanceStatus status) => new()
    {
        ClassSessionId = session, StudentId = Guid.NewGuid(), Status = status, RecordedAt = Now, UpdatedAt = Now
    };

    private ClassAssignment Assignment(DateTime from, DateTime? due, AssignmentStatus status) => new()
    {
        ClassId = classId, Title = "Bài", SourceTitle = "Đề", AvailableFrom = from, DueAt = due, Status = status
    };

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
