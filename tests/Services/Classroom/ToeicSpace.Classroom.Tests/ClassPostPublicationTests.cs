using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassPostPublicationTests
{
    private readonly Guid id = Guid.NewGuid();
    private readonly Guid student = Guid.NewGuid();
    private readonly Guid teacher = Guid.NewGuid();

    private ClassroomDbContext Db(string environment = "Testing", IClassroomRealtime? realtime = null)
    {
        var db = new ClassroomDbContext(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, new Host { EnvironmentName = environment }, realtime);
        db.Classes.Add(new Class { Id = id, Code = "A", Name = "TOEIC 650+" });
        db.ClassInstructors.Add(new ClassInstructor { ClassId = id, TeacherId = teacher });
        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = id, StudentId = student });
        db.SaveChanges();
        return db;
    }

    private static LmsActivityIntegrationEvent[] Events(ClassroomDbContext db) =>
        db.Set<LmsOutboxMessage>().AsNoTracking().AsEnumerable()
            .Select(x => JsonSerializer.Deserialize<LmsActivityIntegrationEvent>(x.Payload)!).ToArray();

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Testing", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    public async Task Feature_gate_selects_one_student_path_and_keeps_staff_notices(string environment, bool enabled)
    {
        await using var db = Db(environment);
        db.ClassAssignments.Add(new ClassAssignment { ClassId = id, Status = AssignmentStatus.Published });
        db.ClassroomMaterials.Add(new ClassroomMaterial { ClassId = id, Status = "Published", Kind = "Link" });
        db.ClassSessions.Add(new ClassSession { ClassId = id, TeacherId = teacher });
        await db.SaveChangesAsync();
        var events = Events(db);
        Assert.Equal(enabled ? 3 : 0, db.ClassPosts.Count());
        var notices = events.Where(x => x.RecipientIds.Contains(student)).ToArray();
        Assert.Equal(3, notices.Length);
        Assert.All(notices, e => Assert.Equal(enabled, e.Activity == LmsActivity.ClassPostCreated));
        Assert.Contains(events, e => e.Activity == LmsActivity.ClassroomMaterialPublished && e.RecipientIds.Contains(teacher));
        Assert.Contains(events, e => e.Activity == LmsActivity.SessionAdded && e.RecipientIds.Contains(teacher));
        if (!enabled)
        {
            Assert.Contains(notices, e => e.Activity == LmsActivity.AssignmentPublished);
            Assert.Contains(notices, e => e.Activity == LmsActivity.ClassroomMaterialAdded);
            Assert.All(notices, e => Assert.Null(e.Post));
        }
    }

    [Theory]
    [InlineData(AssignmentKind.Test)]
    [InlineData(AssignmentKind.PracticeSet)]
    [InlineData(AssignmentKind.FileAssignment)]
    public async Task Assignment_has_one_publication_and_live_authorized_details(AssignmentKind kind)
    {
        await using var db = Db();
        var repo = new PostRepository(db);
        var a = new ClassAssignment { ClassId = id, Kind = kind, Title = "Before", CreatedBy = teacher,
            AvailableFrom = DateTime.UtcNow, Instructions = "private instructions" };
        db.Add(a);
        await db.SaveChangesAsync();
        Assert.Empty(db.ClassPosts);
        a.SetStatus(AssignmentStatus.Published, DateTime.UtcNow);
        a.Touch(teacher, DateTime.UtcNow);
        await db.SaveChangesAsync();
        var post = Assert.Single(db.ClassPosts);
        Assert.Equal((a.Id, teacher), (post.ReferenceId, post.AuthorId));
        a.Title = "After";
        a.DueAt = DateTime.UtcNow.AddDays(1);
        await db.SaveChangesAsync();
        var dto = Assert.Single((await repo.ReadAsync(id, post.Id, student, 1, 20, default)).Items);
        Assert.Equal("After", dto.Title);
        Assert.Equal(kind.ToString(), dto.Resource!.Kind);
        Assert.Equal(a.DueAt, dto.Resource.DueAt);
        Assert.DoesNotContain("private", JsonSerializer.Serialize(dto));
        a.Status = AssignmentStatus.Draft;
        await db.SaveChangesAsync();
        Assert.Null(await repo.FindAsync(id, post.Id, default));
        Assert.Empty((await repo.ReadAsync(id, null, student, 1, 20, default)).Items);
        a.Status = AssignmentStatus.Published;
        await db.SaveChangesAsync();
        Assert.Equal(post.Id, Assert.Single(db.ClassPosts).Id);
        Assert.Equal(post.Id, Assert.Single(Events(db)).Id);
        db.Remove(a);
        await db.SaveChangesAsync();
        Assert.Null(await repo.FindAsync(id, post.Id, default));
    }

    [Theory]
    [InlineData("Link")]
    [InlineData("File")]
    public async Task Material_republish_preserves_identity_and_moderation(string kind)
    {
        await using var db = Db();
        var repo = new PostRepository(db);
        var m = new ClassroomMaterial { ClassId = id, Kind = kind, Title = "Old", ObjectKey = "secret",
            ExternalUrl = "https://private", ClassSessionId = Guid.NewGuid(), CreatedBy = Guid.NewGuid() };
        db.Add(m);
        await db.SaveChangesAsync();
        Assert.Empty(db.ClassPosts);
        m.PublisherId = teacher;
        m.Status = "Published";
        await db.SaveChangesAsync();
        var p = Assert.Single(db.ClassPosts);
        Assert.Equal(teacher, p.AuthorId);
        m.Title = "Updated";
        await db.SaveChangesAsync();
        var dto = Assert.Single((await repo.ReadAsync(id, p.Id, student, 1, 10, default)).Items);
        Assert.Equal("Updated", dto.Title);
        Assert.Equal(m.ClassSessionId, dto.Resource!.ClassSessionId);
        Assert.DoesNotContain("private", JsonSerializer.Serialize(dto));
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(dto));
        m.Status = "Draft";
        await db.SaveChangesAsync();
        Assert.Null(await repo.FindAsync(id, p.Id, default));
        Assert.Empty((await repo.ReadAsync(id, p.Id, student, 1, 10, default)).Items);
        m.Status = "Published";
        await db.SaveChangesAsync();
        Assert.Equal(p.Id, (await repo.FindAsync(id, p.Id, default))!.Id);
        p.DeletedAt = DateTime.UtcNow;
        m.Status = "Draft";
        await db.SaveChangesAsync();
        m.Status = "Published";
        await db.SaveChangesAsync();
        Assert.Empty(db.ClassPosts);
        Assert.Single(Events(db), x => x.RecipientIds.Contains(student));
        Assert.Single(db.ClassPosts.IgnoreQueryFilters());
    }

    [Fact]
    public async Task Foreign_and_deleted_sources_never_pass_the_shared_read_filter()
    {
        await using var db = Db();
        var repo = new PostRepository(db);
        var a = new ClassAssignment { ClassId = Guid.NewGuid(), Status = AssignmentStatus.Published };
        var m = new ClassroomMaterial { ClassId = Guid.NewGuid(), Status = "Published" };
        var p = new ClassPost { ClassId = id, PostType = "Assignment", ReferenceId = a.Id };
        var q = new ClassPost { ClassId = id, PostType = "Material", ReferenceId = m.Id };
        db.AddRange(a, m, p, q);
        db.SaveChanges();
        Assert.Null(await repo.FindAsync(id, p.Id, default));
        Assert.Null(await repo.FindAsync(id, q.Id, default));
        m.ClassId = id;
        db.SaveChanges();
        Assert.NotNull(await repo.FindAsync(id, q.Id, default));
        db.Remove(m);
        await db.SaveChangesAsync();
        Assert.Null(await repo.FindAsync(id, q.Id, default));
    }

    [Fact]
    public async Task Thirty_students_receive_each_post_once_without_an_extra_publisher_notice()
    {
        await using var db = Db();
        var students = Enumerable.Range(0, 29).Select(_ => Guid.NewGuid()).Append(student).ToArray();
        foreach (var user in students.Take(29)) db.Add(new ClassEnrollment { ClassId = id, StudentId = user });
        for (var i = 0; i < 2; i++)
            db.Add(new ClassEnrollment { ClassId = id, StudentId = Guid.NewGuid(), Status = EnrollmentStatus.Withdrawn });
        db.SaveChanges();
        var schedule = new ClassSchedule { ClassId = id, TeacherId = teacher };
        db.AddRange(new ClassPost { ClassId = id, AuthorId = teacher, PostType = "Announcement" },
            new ClassPost { ClassId = id, AuthorId = student, PostType = "Discussion" },
            new ClassAssignment { ClassId = id, CreatedBy = teacher, Status = AssignmentStatus.Published },
            new ClassroomMaterial { ClassId = id, CreatedBy = teacher, Status = "Published" },
            schedule, new ClassScheduleAudit { ClassScheduleId = schedule.Id, ActorId = teacher, Action = "Created" });
        await db.SaveChangesAsync();
        Assert.Equal(5, db.ClassPosts.Count());
        var events = Events(db);
        Assert.Equal(5, events.Length);
        Assert.All(events, e =>
        {
            Assert.Equal(LmsActivity.ClassPostCreated, e.Activity);
            Assert.Equal(students.Order(), e.RecipientIds.Order());
        });
    }

    [Fact]
    public async Task Snapshot_includes_student_author_once_and_excludes_withdrawals_and_late_joiners()
    {
        await using var db = Db();
        db.ClassEnrollments.AddRange(
            new ClassEnrollment { ClassId = id, StudentId = student },
            new ClassEnrollment { ClassId = Guid.NewGuid(), StudentId = Guid.NewGuid() },
            new ClassEnrollment { ClassId = id, StudentId = Guid.NewGuid(), Status = EnrollmentStatus.Withdrawn },
            new ClassEnrollment { ClassId = id, StudentId = Guid.NewGuid(), WithdrawnAt = DateTime.UtcNow });
        db.SaveChanges();
        var p = new ClassPost { ClassId = id, AuthorId = student, PostType = "Discussion", Content = new string('x', 500) };
        db.Add(p);
        await db.SaveChangesAsync();
        db.Add(new ClassEnrollment { ClassId = id, StudentId = Guid.NewGuid() });
        db.SaveChanges();
        p.Content = "New";
        p.IsPinned = true;
        p.AllowReplies = false;
        await db.SaveChangesAsync();
        var repo = new PostRepository(db);
        await repo.SetHeartAsync(id, p.Id, student, true, default);
        await repo.SetHeartAsync(id, p.Id, student, false, default);
        var published = Assert.Single(Events(db));
        Assert.Equal(student, Assert.Single(published.RecipientIds));
        Assert.Equal(p.Id, published.Id);
        Assert.Equal(100, published.Detail.Length);
    }

    [Fact]
    public async Task No_students_still_persists_post_but_deleted_class_cannot_publish()
    {
        await using var db = Db();
        db.ClassEnrollments.RemoveRange(db.ClassEnrollments);
        db.SaveChanges();
        db.Add(new ClassPost { ClassId = id, PostType = "Announcement" });
        await db.SaveChangesAsync();
        Assert.Single(db.ClassPosts);
        Assert.Empty(Events(db));
        db.Classes.Single().Status = ClassStatus.Deleted;
        db.SaveChanges();
        db.Add(new ClassAssignment { ClassId = id, Status = AssignmentStatus.Published });
        await Assert.ThrowsAsync<ClassRuleException>(() => db.SaveChangesAsync());
        Assert.Single(db.ClassPosts);
        Assert.Empty(Events(db));
    }

    [Theory]
    [InlineData("Teacher", true)]
    [InlineData("Admin", true)]
    [InlineData("User", true)]
    [InlineData("Withdrawn", false)]
    [InlineData("Unassigned", false)]
    [InlineData("Self", false)]
    [InlineData("System", false)]
    public async Task Reply_notifies_only_an_author_who_still_has_access(string role, bool notify)
    {
        await using var db = Db();
        Guid? author = role switch
        {
            "Teacher" => teacher, "User" => student, "Self" => student,
            "System" => null, _ => Guid.NewGuid()
        };
        if (role == "Admin") db.Teachers.Add(new TeacherReadModel { TeacherId = author!.Value, Role = "Admin", Status = "Active" });
        if (role == "Withdrawn") db.ClassEnrollments.Add(new ClassEnrollment
            { ClassId = id, StudentId = author!.Value, Status = EnrollmentStatus.Withdrawn });
        if (role == "Unassigned") db.ClassInstructors.Add(new ClassInstructor
            { ClassId = id, TeacherId = author!.Value, UnassignedAt = DateTime.UtcNow });
        var p = new ClassPost { ClassId = id, AuthorId = author, PostType = "Discussion" };
        db.Add(p);
        db.SaveChanges();
        var reply = new ClassPostReply { PostId = p.Id, AuthorId = role == "User" ? teacher : student, Content = "Yes" };
        db.Add(reply);
        await db.SaveChangesAsync();
        reply.Content = "edit";
        await db.SaveChangesAsync();
        reply.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (!notify) Assert.Empty(Events(db));
        else
        {
            var message = Assert.Single(Events(db));
            Assert.Equal(author, Assert.Single(message.RecipientIds));
            Assert.Equal(reply.Id, message.Id);
            Assert.Equal(reply.Id, message.Post!.ReplyId);
            Assert.Equal(role, message.Post.RecipientRole);
        }
    }

    [Fact]
    public void Schedule_ignores_reordering_but_publishes_a_new_exclusion()
    {
        var before = new ClassSchedule { DaysOfWeek = [DayOfWeek.Monday, DayOfWeek.Wednesday] };
        var after = new ClassSchedule { Id = before.Id, DaysOfWeek = [DayOfWeek.Wednesday, DayOfWeek.Monday], Version = 3 };
        Assert.Null(PostPublicationRules.Schedule(after, before, teacher));
        after.ExcludeDates.Add(new DateOnly(2026, 12, 14));
        var post = PostPublicationRules.Schedule(after, before, teacher);
        Assert.Equal($"schedule:{before.Id:N}:updated:3", post!.SourceEventId);
        Assert.Equal(teacher, post.AuthorId);
    }

    [Fact]
    public void Staff_notice_excludes_publisher_students_and_duplicates()
    {
        var other = Guid.NewGuid();
        var recipients = PostNotificationRules.StaffRecipients([teacher, student, Guid.Empty, other, other],
            teacher, [student]);
        Assert.Equal(other, Assert.Single(recipients));
    }

    [Fact]
    public void Reply_requires_active_author_and_current_membership()
    {
        Assert.Null(PostNotificationRules.ReplyRecipientRole(student, student, "User", true, false, true));
        Assert.Null(PostNotificationRules.ReplyRecipientRole(student, teacher, "User", false, false, true));
        Assert.Null(PostNotificationRules.ReplyRecipientRole(teacher, student, "Teacher", true, false, true));
        Assert.Equal("Teacher", PostNotificationRules.ReplyRecipientRole(teacher, student, "Teacher", true, true, false));
    }

    [Fact]
    public async Task Recurrence_creates_one_activity_per_change_and_skips_internal_cancellations()
    {
        var recorder = new Recorder();
        await using var db = Db(realtime: recorder);
        var schedule = new ClassSchedule { ClassId = id, TeacherId = teacher, DaysOfWeek = [DayOfWeek.Monday] };
        var sessions = Enumerable.Range(1, 10).Select(i => new ClassSession
            { ClassId = id, TeacherId = teacher, ClassScheduleId = schedule.Id, StartAt = DateTime.UtcNow.AddDays(i) }).ToArray();
        db.Add(schedule);
        db.AddRange(sessions);
        await db.SaveChangesAsync();
        Assert.Single(db.ClassPosts);
        schedule.StartTime = new TimeOnly(10, 30);
        schedule.Version++;
        foreach (var s in sessions)
        {
            s.Status = SessionStatus.Cancelled;
            db.Add(new ClassSessionAudit { ClassSessionId = s.Id, Action = "CancelledBySchedule" });
        }
        await db.SaveChangesAsync();
        schedule.Version++;
        schedule.DaysOfWeek = [DayOfWeek.Monday];
        await db.SaveChangesAsync();
        Assert.Equal(2, db.ClassPosts.Count());
        Assert.Equal(2, Events(db).Count(x => x.RecipientIds.Contains(student)));
        Assert.Equal(2, recorder.Changes.Count);
    }

    [Fact]
    public async Task Session_updates_and_meeting_transitions_require_actual_changes()
    {
        var recorder = new Recorder();
        await using var db = Db(realtime: recorder);
        var s = new ClassSession { ClassId = id, TeacherId = teacher, StartAt = DateTime.UtcNow.AddDays(-1),
            Notes = "private", Title = "Listening" };
        var meeting = new InstantMeeting { ClassId = id, TeacherId = teacher, SpaceName = "private" };
        db.AddRange(s, meeting);
        await db.SaveChangesAsync();
        Assert.Single(db.ClassPosts);
        for (var i = 0; i < 2; i++)
        {
            s.StartAt = s.StartAt.AddHours(1);
            s.Version++;
            await db.SaveChangesAsync();
        }
        s.Status = SessionStatus.Cancelled;
        s.Version++;
        await db.SaveChangesAsync();
        meeting.MeetingUrl = "https://private";
        await db.SaveChangesAsync();
        meeting.EndedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        meeting.ConferenceEndConfirmed = true;
        await db.SaveChangesAsync();
        Assert.Equal(6, db.ClassPosts.Count());
        Assert.Equal(6, Events(db).Count(x => x.RecipientIds.Contains(student)));
        Assert.DoesNotContain("private", JsonSerializer.Serialize(Events(db)));
        Assert.DoesNotContain("private", JsonSerializer.Serialize(db.ClassPosts.ToList()));
        Assert.Equal(6, recorder.Changes.Count);
    }

    private sealed class Recorder : IClassroomRealtime
    {
        public List<PostChangeKind> Kinds { get; } = [];
        public List<PostChange> Changes { get; } = [];
        public bool Fail { get; init; }
        public Task PublishAsync(PostChangeKind kind, PostChange change)
        {
            Kinds.Add(kind);
            Changes.Add(change);
            if (Fail) throw new IOException("offline");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Effective_mutations_only_and_private_heart_state()
    {
        var recorder = new Recorder();
        await using var db = Db(realtime: recorder);
        var post = new ClassPost { ClassId = id, AuthorId = teacher, PostType = "Discussion", Content = "a" };
        db.Add(post);
        await db.SaveChangesAsync();
        var repo = new PostRepository(db);
        foreach (var add in new[] { false, true, true, false, false })
            Assert.Equal(add, (await repo.SetHeartAsync(id, post.Id, student, add, default)).IsHeartedByMe);
        var reply = new ClassPostReply { AuthorId = student, PostId = post.Id, Content = "b" };
        db.Add(reply);
        post.Version = Guid.NewGuid();
        await db.SaveChangesAsync();
        reply.Content = "c";
        await db.SaveChangesAsync();
        reply.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        post.AllowReplies = false;
        await db.SaveChangesAsync();
        post.Version = Guid.NewGuid();
        await db.SaveChangesAsync();
        foreach (var pin in new[] { true, false })
        {
            post.IsPinned = pin;
            await db.SaveChangesAsync();
        }
        post.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        Assert.Equal(new[] { PostChangeKind.PostCreated, PostChangeKind.PostHeartChanged, PostChangeKind.PostHeartChanged,
            PostChangeKind.PostReplyCreated, PostChangeKind.PostReplyUpdated, PostChangeKind.PostReplyDeleted,
            PostChangeKind.PostReplyPermissionChanged, PostChangeKind.PostPinnedChanged, PostChangeKind.PostPinnedChanged,
            PostChangeKind.PostDeleted }, recorder.Kinds);
        Assert.Equal(reply.Id, recorder.Changes[3].ReplyId);
        Assert.Equal(2, Events(db).Length);
        Assert.DoesNotContain("isHeartedByMe", JsonSerializer.Serialize(recorder.Changes));
        await Assert.ThrowsAsync<ClassRuleException>(() => repo.SetHeartAsync(id, post.Id, student, true, default));
        Assert.Equal(10, recorder.Kinds.Count);
    }

    [Fact]
    public async Task Source_visibility_reuses_post_and_does_not_repeat_outbox()
    {
        var recorder = new Recorder();
        await using var db = Db(realtime: recorder);
        var source = new ClassroomMaterial { ClassId = id, Status = "Published", CreatedBy = teacher };
        db.Add(source);
        await db.SaveChangesAsync();
        source.Status = "Draft";
        await db.SaveChangesAsync();
        source.Status = "Published";
        await db.SaveChangesAsync();
        db.Remove(source);
        await db.SaveChangesAsync();
        Assert.Equal(new[] { PostChangeKind.PostCreated, PostChangeKind.PostVisibilityChanged,
            PostChangeKind.PostVisibilityChanged, PostChangeKind.PostVisibilityChanged }, recorder.Kinds);
        Assert.Single(recorder.Changes.Select(x => x.PostId).Distinct());
        Assert.Single(Events(db));
    }

    [Fact]
    public async Task Delivery_failure_preserves_business_state_and_disabled_mode_never_dispatches()
    {
        foreach (var enabled in new[] { true, false })
        {
            var recorder = new Recorder { Fail = true };
            await using var db = Db(enabled ? "Testing" : "Staging", recorder);
            db.Add(new ClassAssignment { ClassId = id, Status = AssignmentStatus.Published });
            await db.SaveChangesAsync();
            Assert.Single(db.ClassAssignments);
            Assert.Single(Events(db));
            Assert.Equal(enabled ? 1 : 0, recorder.Changes.Count);
            Assert.Equal(recorder.Changes.Count, db.ClassPosts.Count());
        }
    }

    [Fact]
    public async Task Reapplying_default_room_without_a_class_change_keeps_the_effective_session_event()
    {
        var recorder = new Recorder();
        await using var db = Db(realtime: recorder);
        var session = new ClassSession { ClassId = id, ClassScheduleId = Guid.NewGuid() };
        db.Add(session);
        db.SaveChanges();
        session.RoomId = Guid.NewGuid();
        session.Version++;
        db.Add(new ClassSessionAudit { ClassSessionId = session.Id, Action = "DefaultRoomChanged" });
        await db.SaveChangesAsync();
        Assert.Equal(PostChangeKind.PostCreated, Assert.Single(recorder.Kinds));
        Assert.Equal(session.Id, Assert.Single(db.ClassPosts).ReferenceId);
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Classroom.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
