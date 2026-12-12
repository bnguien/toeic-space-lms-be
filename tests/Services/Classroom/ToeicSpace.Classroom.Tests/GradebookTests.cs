using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetGradebookPublication;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportAdminClassReport;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportGradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetAdminClassReport;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetGradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetStudentProgress;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Services.Gradebook;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class GradebookCalculatorTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Test1 = Guid.NewGuid();
    private static readonly Guid Set1 = Guid.NewGuid();

    private static ClassAssignmentRef Assignment(AssignmentKind kind, Guid source, DateTime? due, bool publish = false) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "A", kind, source, Now.AddDays(-30), due, publish);

    private static AssessmentAttempt Attempt(Guid? test, Guid? set, string mode, DateTime at, int total = 0, int correct = 0,
        int questions = 0, Guid? user = null, Guid? assignmentId = null) =>
        new(Guid.NewGuid(), user ?? Guid.NewGuid(), test, set, mode, "t", at, at.AddMinutes(30), 1800, total, 0, 0,
            correct, questions, assignmentId, "Completed");

    [Fact]
    public void Score_percent_uses_990_for_full_tests_and_correct_over_total_for_practice()
    {
        Assert.Equal(50.0, GradebookCalculator.ScorePercent(Attempt(Test1, null, "FullTest", Now, total: 495)));
        Assert.Equal(75.0, GradebookCalculator.ScorePercent(Attempt(null, Set1, "Practice", Now, correct: 15, questions: 20)));
        Assert.Null(GradebookCalculator.ScorePercent(Attempt(null, Set1, "PartPractice", Now, questions: 0)));
        Assert.Equal(100.0, GradebookCalculator.ScorePercent(Attempt(Test1, null, "FullTest", Now, total: 5000)));
    }

    [Fact]
    public void Best_attempt_is_official_and_ties_go_to_the_earliest()
    {
        var a = Assignment(AssignmentKind.PracticeSet, Set1, Now.AddDays(5));
        var low = Attempt(null, Set1, "Practice", Now.AddDays(-3), correct: 10, questions: 20);
        var high = Attempt(null, Set1, "Practice", Now.AddDays(-2), correct: 18, questions: 20);
        var tie = Attempt(null, Set1, "Practice", Now.AddDays(-1), correct: 18, questions: 20);
        var cell = GradebookCalculator.BuildCell(a, high.UserId,
            [.. new[] { low, high, tie }.Select(x => x with { UserId = high.UserId, AssignmentId = a.AssignmentId })],
            Now, published: false, studentView: false);
        Assert.Equal(high.AttemptId, cell.AttemptId);
        Assert.Equal(90.0, cell.ScorePercent);
        Assert.Equal(3, cell.AttemptCount);
        Assert.Equal(CellStatus.Completed, cell.Status);
    }

    [Fact]
    public void Attempts_for_other_sources_or_before_availability_are_ignored()
    {
        var a = Assignment(AssignmentKind.Test, Test1, Now.AddDays(5));
        var other = Attempt(Guid.NewGuid(), null, "FullTest", Now.AddDays(-1), total: 900);
        var early = Attempt(Test1, null, "FullTest", a.AvailableFrom.AddDays(-1), total: 900);
        Assert.Equal(CellStatus.NotStarted,
            GradebookCalculator.BuildCell(a, other.UserId,
                [other with { AssignmentId = a.AssignmentId }, early with { UserId = other.UserId, AssignmentId = a.AssignmentId }],
                Now, false, false).Status);
    }

    [Theory]
    [InlineData(AssignmentKind.Test)]
    [InlineData(AssignmentKind.PracticeSet)]
    public void Same_source_attempts_require_the_right_assignment_student_and_completion(AssignmentKind kind)
    {
        var source = kind == AssignmentKind.Test ? Test1 : Set1;
        var first = Assignment(kind, source, Now.AddDays(1));
        var second = Assignment(kind, source, Now.AddDays(1));
        var studentId = Guid.NewGuid();
        var test = kind == AssignmentKind.Test;
        var valid = Attempt(test ? source : null, test ? null : source, test ? "FullTest" : "Practice",
            Now.AddDays(-1), total: 495, correct: 5, questions: 10, user: studentId, assignmentId: first.AssignmentId);
        var attempts = new[] { valid,
            valid with { AttemptId = Guid.NewGuid(), AssignmentId = null, TotalScore = 990, TotalCorrect = 10 },
            valid with { AttemptId = Guid.NewGuid(), AssignmentId = second.AssignmentId, TotalScore = 792, TotalCorrect = 8 },
            valid with { AttemptId = Guid.NewGuid(), UserId = Guid.NewGuid(), TotalScore = 990, TotalCorrect = 10 },
            valid with { AttemptId = Guid.NewGuid(), Status = "InProgress" },
            valid with { AttemptId = Guid.NewGuid(), Status = "Abandoned" },
            valid with { AttemptId = Guid.NewGuid(), EndTime = null }
        };

        Assert.Equal(50, GradebookCalculator.BuildCell(first, studentId, attempts, Now, true, false).ScorePercent);
        Assert.Equal(80, GradebookCalculator.BuildCell(second, studentId, attempts, Now, true, false).ScorePercent);
        Assert.Null(GradebookCalculator.BuildCell(first, studentId, [attempts[1]], Now, true, false).ScorePercent);
    }

    [Fact]
    public void Missing_work_is_overdue_only_after_the_due_date()
    {
        Assert.Equal(CellStatus.Overdue, GradebookCalculator.BuildCell(
            Assignment(AssignmentKind.Test, Test1, Now.AddHours(-1)), Guid.NewGuid(), [], Now, false, false).Status);
        Assert.Equal(CellStatus.NotStarted, GradebookCalculator.BuildCell(
            Assignment(AssignmentKind.Test, Test1, Now.AddHours(1)), Guid.NewGuid(), [], Now, false, false).Status);
        Assert.Equal(CellStatus.NotStarted, GradebookCalculator.BuildCell(
            Assignment(AssignmentKind.Test, Test1, null), Guid.NewGuid(), [], Now, false, false).Status);
    }

    [Fact]
    public void Submission_after_the_due_date_is_late_but_counts_as_completed()
    {
        var a = Assignment(AssignmentKind.PracticeSet, Set1, Now.AddDays(-2));
        var late = Attempt(null, Set1, "Practice", Now.AddDays(-1), correct: 10, questions: 10);
        var row = GradebookCalculator.BuildRow(new(late.UserId, "S", "s@x", Now), [a], [late with { AssignmentId = a.AssignmentId }],
            AttendanceCounts.Empty, Now, new HashSet<Guid>(), false);
        Assert.Equal(CellStatus.Late, row.Cells[0].Status);
        Assert.Equal(1, row.Completed);
        Assert.Equal(0, row.Overdue);
        Assert.Equal(100.0, row.CompletionRate);
    }

    [Fact]
    public void Unpublished_scores_are_hidden_from_students_and_excluded_from_their_average()
    {
        var hidden = Assignment(AssignmentKind.Test, Test1, Now.AddDays(5), publish: true);
        var visible = Assignment(AssignmentKind.PracticeSet, Set1, Now.AddDays(5));
        var student = new GradebookStudent(Guid.NewGuid(), "S", "s@x", Now);
        var attempts = new[]
        {
            Attempt(Test1, null, "FullTest", Now.AddDays(-1), total: 990, user: student.StudentId, assignmentId: hidden.AssignmentId),
            Attempt(null, Set1, "Practice", Now.AddDays(-1), correct: 5, questions: 10, user: student.StudentId, assignmentId: visible.AssignmentId)
        };

        var asStudent = GradebookCalculator.BuildRow(student, [hidden, visible], attempts, AttendanceCounts.Empty, Now,
            new HashSet<Guid>(), studentView: true);
        Assert.Equal(CellStatus.Pending, asStudent.Cells[0].Status);
        Assert.Null(asStudent.Cells[0].ScorePercent);
        Assert.Null(asStudent.Cells[0].RawScore);
        Assert.Null(asStudent.Cells[0].AttemptId);
        Assert.Equal(50.0, asStudent.AveragePercent);
        Assert.Equal(2, asStudent.Completed);

        var published = GradebookCalculator.BuildRow(student, [hidden, visible], attempts, AttendanceCounts.Empty, Now,
            new HashSet<Guid> { hidden.AssignmentId }, studentView: true);
        Assert.Equal(100.0, published.Cells[0].ScorePercent);
        Assert.Equal(75.0, published.AveragePercent);

        var asTeacher = GradebookCalculator.BuildRow(student, [hidden, visible], attempts, AttendanceCounts.Empty, Now,
            new HashSet<Guid>(), studentView: false);
        Assert.Equal(100.0, asTeacher.Cells[0].ScorePercent);
    }

    [Fact]
    public void Attendance_rate_counts_late_as_present_and_ignores_excused()
    {
        Assert.Equal(75.0, GradebookCalculator.AttendanceRate(new(2, 1, 1, 5)));
        Assert.Null(GradebookCalculator.AttendanceRate(new(0, 0, 0, 3)));
        Assert.Equal(100.0, GradebookCalculator.AttendanceRate(new(4, 0, 0, 0)));
    }

    [Fact]
    public void Summary_aggregates_across_students_and_assignments()
    {
        var a1 = Assignment(AssignmentKind.PracticeSet, Set1, Now.AddDays(-1));
        var s1 = new GradebookStudent(Guid.NewGuid(), "An", "an@x", Now);
        var s2 = new GradebookStudent(Guid.NewGuid(), "Binh", "binh@x", Now);
        var attempts = new[] { Attempt(null, Set1, "Practice", Now.AddDays(-2), correct: 8, questions: 10, user: s1.StudentId, assignmentId: a1.AssignmentId) };
        var attendance = new Dictionary<Guid, AttendanceCounts>
            { [s1.StudentId] = new(3, 0, 1, 0), [s2.StudentId] = new(1, 0, 3, 0) };
        var rows = new[] { s1, s2 }.Select(s => GradebookCalculator.BuildRow(s, [a1],
            [.. attempts.Where(x => x.UserId == s.StudentId)], attendance[s.StudentId], Now, new HashSet<Guid>(), false)).ToList();
        var summary = GradebookCalculator.BuildSummary(rows, 1, attendance);
        Assert.Equal(2, summary.StudentCount);
        Assert.Equal(80.0, summary.AveragePercent);
        Assert.Equal(50.0, summary.CompletionRate);
        Assert.Equal(1, summary.OverdueCount);
        Assert.Equal(50.0, summary.AttendanceRate);
    }

    [Fact]
    public void Search_filter_sort_apply_to_rows()
    {
        GradebookRowDto Row(string name, int assigned, int completed, int overdue, double? avg, double? att) =>
            new(Guid.NewGuid(), name, name.ToLowerInvariant() + "@x.com", assigned, completed, overdue,
                0, avg, att, 0, []);
        var rows = new[]
        {
            Row("Chi", 2, 2, 0, 90, 100), Row("An", 2, 1, 1, 50, 60), Row("Binh", 2, 0, 2, null, null)
        };
        string[] Names(GradebookQueryOptions o) => [.. GradebookCalculator.Apply(rows, o).Select(r => r.Name)];

        Assert.Equal(["An", "Binh", "Chi"], Names(new()));
        Assert.Equal(["An"], Names(new(Search: "an@")));
        Assert.Equal(["An", "Binh"], Names(new(Filter: "overdue")));
        Assert.Equal(["An", "Binh"], Names(new(Filter: "incomplete")));
        Assert.Equal(["An"], Names(new(Filter: "lowAttendance")));
        Assert.Equal(["Chi", "An", "Binh"], Names(new(Sort: "average", Descending: true)));
        Assert.Equal(["Binh", "An", "Chi"], Names(new(Sort: "average")));
        Assert.Equal(["Binh", "An", "Chi"], Names(new(Sort: "overdue", Descending: true)).Take(3).ToArray());
    }
}

public sealed class GradebookFeatureTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }

    private sealed class FeatureRunner(
        IGradebookDataReader reader,
        IGradebookPublicationRepository publications,
        IClassAssignmentSource assignments,
        IAssessmentResultsClient assessment,
        IGradebookExporter exporter,
        TimeProvider clock)
    {
        public Task<GradebookDto> GetGradebookAsync(
            Guid classId, Guid actor, string role, GradebookQueryOptions options, CancellationToken ct) =>
            new GetGradebookHandler(reader, assignments, assessment, clock)
                .Handle(new GetGradebookQuery(classId, actor, role, options), ct);

        public Task<byte[]> ExportGradebookAsync(
            Guid classId, Guid actor, string role, GradebookQueryOptions options, CancellationToken ct) =>
            new ExportGradebookHandler(reader, assignments, assessment, exporter, clock)
                .Handle(new ExportGradebookQuery(classId, actor, role, options), ct);

        public Task<StudentProgressDto> GetStudentProgressAsync(
            Guid classId, Guid studentId, Guid actor, string role, CancellationToken ct) =>
            new GetStudentProgressHandler(reader, assignments, assessment, clock)
                .Handle(new GetStudentProgressQuery(classId, studentId, actor, role), ct);

        public Task<StudentProgressDto> GetMyResultsAsync(Guid classId, Guid studentId, CancellationToken ct) =>
            new GetMyClassResultsHandler(reader, assignments, assessment, clock)
                .Handle(new GetMyClassResultsQuery(classId, studentId), ct);

        public Task SetPublicationAsync(
            Guid classId, Guid assignmentId, Guid actor, string role, bool published, CancellationToken ct) =>
            new SetGradebookPublicationHandler(reader, publications, assignments)
                .Handle(new SetGradebookPublicationCommand(classId, assignmentId, actor, role, published), ct);

        public Task<ClassReportDto> GetReportAsync(
            string? search, ClassStatus? status, string? sort, bool descending, int page, int pageSize, CancellationToken ct) =>
            new GetAdminClassReportHandler(reader, assignments, assessment, clock)
                .Handle(new GetAdminClassReportQuery(search, status, sort, descending, page, pageSize), ct);

        public Task<byte[]> ExportReportAsync(
            string? search, ClassStatus? status, string? sort, bool descending, CancellationToken ct) =>
            new ExportAdminClassReportHandler(reader, assignments, assessment, exporter, clock)
                .Handle(new ExportAdminClassReportQuery(search, status, sort, descending), ct);
    }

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

    private sealed class World
    {
        public ClassroomDbContext Db = new(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public Class Cls = new() { Code = "TOEIC-1", Name = "Toeic 1", Status = ClassStatus.Active };
        public Class OtherCls = new() { Code = "TOEIC-2", Name = "Toeic 2", Status = ClassStatus.Active };
        public Guid Teacher = Guid.NewGuid();
        public Guid OtherTeacher = Guid.NewGuid();
        public Guid Alice = Guid.NewGuid();
        public Guid Bob = Guid.NewGuid();
        public Guid Outsider = Guid.NewGuid();
        public Guid SetId = Guid.NewGuid();
        public Guid TestId = Guid.NewGuid();
        public Guid PracticeId = Guid.NewGuid();
        public Guid ExamId = Guid.NewGuid();
        public Guid OtherExamId = Guid.NewGuid();
        public ClassAssignmentRef Practice = null!;
        public ClassAssignmentRef Exam = null!;
        public FakeAssessment Assessment = null!;

        public Task<FeatureRunner> BuildAsync(params AssessmentAttempt[] attempts) => BuildAsync(false, attempts);

        public async Task<FeatureRunner> BuildAsync(bool sharedExam, params AssessmentAttempt[] attempts)
        {
            Practice = new(PracticeId, Cls.Id, "Practice 1", AssignmentKind.PracticeSet, SetId, Now.AddDays(-20), Now.AddDays(-5), false);
            Exam = new(ExamId, Cls.Id, "Mock exam", AssignmentKind.Test, TestId, Now.AddDays(-20), Now.AddDays(3), true);
            var assignments = new List<ClassAssignmentRef> { Practice, Exam };
            if (sharedExam)
            {
                assignments.Add(Exam with { AssignmentId = OtherExamId, ClassId = OtherCls.Id });
                Db.ClassEnrollments.Add(new ClassEnrollment { ClassId = OtherCls.Id, StudentId = Alice, EnrolledAt = Now.AddDays(-25) });
            }
            Db.Classes.AddRange(Cls, OtherCls);
            Db.ClassInstructors.Add(new() { ClassId = Cls.Id, TeacherId = Teacher });
            Db.ClassInstructors.Add(new() { ClassId = OtherCls.Id, TeacherId = OtherTeacher });
            Db.Teachers.Add(new() { TeacherId = Teacher, Name = "Ms Teacher" });
            foreach (var (id, name) in new[] { (Alice, "Alice"), (Bob, "Bob"), (Outsider, "Outsider") })
                Db.Students.Add(new() { StudentId = id, Name = name, Email = $"{name.ToLower()}@x.com", Role = "User", Status = "Active" });
            Db.ClassEnrollments.AddRange(new ClassEnrollment { ClassId = Cls.Id, StudentId = Alice, EnrolledAt = Now.AddDays(-25) },
                new ClassEnrollment { ClassId = Cls.Id, StudentId = Bob, EnrolledAt = Now.AddDays(-25) },
                new ClassEnrollment { ClassId = OtherCls.Id, StudentId = Outsider, EnrolledAt = Now.AddDays(-25) });
            var session = new ClassSession { ClassId = Cls.Id, Title = "Buoi 1", StartAt = Now.AddDays(-10), EndAt = Now.AddDays(-10).AddHours(2), Status = SessionStatus.Completed };
            var cancelled = new ClassSession { ClassId = Cls.Id, Title = "Buoi huy", StartAt = Now.AddDays(-9), EndAt = Now.AddDays(-9).AddHours(2), Status = SessionStatus.Cancelled };
            Db.ClassSessions.AddRange(session, cancelled);
            Db.Set<AttendanceRecord>().AddRange(
                new AttendanceRecord { ClassSessionId = session.Id, StudentId = Alice, Status = AttendanceStatus.Present },
                new AttendanceRecord { ClassSessionId = session.Id, StudentId = Bob, Status = AttendanceStatus.Absent },
                new AttendanceRecord { ClassSessionId = cancelled.Id, StudentId = Bob, Status = AttendanceStatus.Absent });
            await Db.SaveChangesAsync();

            Assessment = new FakeAssessment(attempts);
            return new FeatureRunner(new GradebookDataReader(Db),
                new GradebookPublicationRepository(Db, new FixedClock()),
                new FakeAssignments([.. assignments]), Assessment, new GradebookExporter(), new FixedClock());
        }

        public AssessmentAttempt PracticeAttempt(Guid user, int correct, int total = 10) =>
            new(Guid.NewGuid(), user, null, SetId, "Practice", "P", Now.AddDays(-7), Now.AddDays(-7).AddMinutes(20), 1200, 0, 0, 0, correct, total, PracticeId, "Completed");

        public AssessmentAttempt ExamAttempt(Guid user, int score) =>
            new(Guid.NewGuid(), user, TestId, null, "FullTest", "E", Now.AddDays(-2), Now.AddDays(-2).AddHours(2), 7200, score, 0, 0, 0, 200, ExamId, "Completed");
    }

    [Fact]
    public async Task Shared_exam_is_isolated_across_classes_in_results_report_and_exports()
    {
        var w = new World();
        var first = w.ExamAttempt(w.Alice, 495);
        var second = w.ExamAttempt(w.Alice, 792) with { AssignmentId = w.OtherExamId };
        var legacy = w.ExamAttempt(w.Alice, 990) with { AssignmentId = null };
        var service = await w.BuildAsync(true, first, second, legacy);
        await service.SetPublicationAsync(w.Cls.Id, w.ExamId, w.Teacher, "Teacher", true, default);
        await service.SetPublicationAsync(w.OtherCls.Id, w.OtherExamId, w.OtherTeacher, "Teacher", true, default);
        var mine = await service.GetMyResultsAsync(w.Cls.Id, w.Alice, default);
        Assert.Equal(first.AttemptId, Assert.Single(mine.History).AttemptId);
        Assert.Equal(50, mine.Summary.AveragePercent);
        Assert.Equal(80, (await service.GetMyResultsAsync(w.OtherCls.Id, w.Alice, default)).Summary.AveragePercent);

        var report = await service.GetReportAsync(null, null, null, false, 1, 25, default);
        Assert.Equal(50, report.Rows.Single(r => r.ClassId == w.Cls.Id).AveragePercent);
        Assert.Equal(80, report.Rows.Single(r => r.ClassId == w.OtherCls.Id).AveragePercent);

        var bytes = await service.ExportGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default);
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes));
        Assert.Contains(workbook.Worksheet("Bảng điểm").Row(2).CellsUsed(),
            cell => cell.TryGetValue<double>(out var value) && value == 50);
    }

    [Fact]
    public async Task Teacher_sees_only_their_own_class_and_outsiders_get_404()
    {
        var w = new World();
        var service = await w.BuildAsync();
        var board = await service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default);
        Assert.Equal(2, board.Summary.StudentCount);
        Assert.Equal("Ms Teacher", board.Class.TeacherName);

        foreach (var (cls, actor) in new[] { (w.Cls.Id, w.OtherTeacher), (w.Cls.Id, Guid.NewGuid()), (Guid.NewGuid(), w.Teacher) })
        {
            var ex = await Assert.ThrowsAsync<ClassRuleException>(() =>
                service.GetGradebookAsync(cls, actor, "Teacher", new(), default));
            Assert.Equal(404, ex.StatusCode);
        }

        await Assert.ThrowsAsync<ClassRuleException>(() => service.GetGradebookAsync(w.Cls.Id, w.Alice, "User", new(), default));
        Assert.NotNull(await service.GetGradebookAsync(w.Cls.Id, Guid.NewGuid(), "Admin", new(), default));
    }

    [Fact]
    public async Task Unassigned_teacher_loses_access()
    {
        var w = new World();
        var service = await w.BuildAsync();
        (await w.Db.ClassInstructors.SingleAsync(x => x.TeacherId == w.Teacher)).UnassignedAt = Now;
        await w.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ClassRuleException>(() => service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default));
    }

    [Fact]
    public async Task Gradebook_aggregates_assessment_and_classroom_data_per_student()
    {
        var w = new World();
        var service = await w.BuildAsync(w.PracticeAttempt(w.Alice, 9), w.ExamAttempt(w.Alice, 792));

        var board = await service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default);
        var alice = board.Rows.Single(r => r.Name == "Alice");
        var bob = board.Rows.Single(r => r.Name == "Bob");

        Assert.Equal(2, alice.Assigned);
        Assert.Equal(2, alice.Completed);
        Assert.Equal(100.0, alice.CompletionRate);
        Assert.Equal(85.0, alice.AveragePercent);   // (90 + 80) / 2
        Assert.Equal(100.0, alice.AttendanceRate);
        Assert.Equal(1, bob.Overdue);               // practice due 5 days ago, nothing submitted
        Assert.Equal(0.0, bob.CompletionRate);
        Assert.Equal(0.0, bob.AttendanceRate);      // cancelled session is ignored: 1 absent of 1
        Assert.Equal(1, bob.AttendanceRecorded);
        Assert.Equal(50.0, board.Summary.AttendanceRate);
        Assert.Equal(1, board.Summary.OverdueCount);
        Assert.Equal(2, board.Assignments.Count);
        Assert.Equal(90.0, board.Assignments.Single(a => a.Title == "Practice 1").AveragePercent);
        Assert.Single(w.Assessment.Calls);
        Assert.Equal(2, w.Assessment.Calls[0].Length);
    }

    [Fact]
    public async Task Assessment_is_asked_only_about_the_roster_never_about_other_classes_students()
    {
        var w = new World();
        var service = await w.BuildAsync(w.PracticeAttempt(w.Outsider, 10));
        var board = await service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default);
        Assert.DoesNotContain(w.Outsider, w.Assessment.Calls.SelectMany(x => x));
        Assert.All(board.Rows, r => Assert.NotEqual(w.Outsider, r.StudentId));
    }

    [Fact]
    public async Task Students_see_only_published_scores_and_only_their_own_data()
    {
        var w = new World();
        var service = await w.BuildAsync(w.PracticeAttempt(w.Alice, 8), w.ExamAttempt(w.Alice, 990),
            w.ExamAttempt(w.Bob, 100));
        var world = w;

        var mine = await service.GetMyResultsAsync(world.Cls.Id, world.Alice, default);
        Assert.Equal(world.Alice, mine.StudentId);
        var exam = mine.Summary.Cells.Single(c => c.AssignmentId == world.Exam.AssignmentId);
        Assert.Equal(CellStatus.Pending, exam.Status);
        Assert.Null(exam.ScorePercent);
        Assert.Equal(80.0, mine.Summary.AveragePercent);
        Assert.All(mine.History.Where(h => h.AssignmentId == world.Exam.AssignmentId), h =>
        {
            Assert.False(h.ScoreVisible);
            Assert.Null(h.ScorePercent);
            Assert.Null(h.RawScore);
        });
        Assert.DoesNotContain(world.Bob, world.Assessment.Calls.SelectMany(x => x));

        await service.SetPublicationAsync(world.Cls.Id, world.Exam.AssignmentId, world.Teacher, "Teacher", true, default);
        var after = await service.GetMyResultsAsync(world.Cls.Id, world.Alice, default);
        Assert.Equal(100.0, after.Summary.Cells.Single(c => c.AssignmentId == world.Exam.AssignmentId).ScorePercent);
        Assert.Equal(90.0, after.Summary.AveragePercent);
        Assert.Equal(2, after.Trend.Count);

        await service.SetPublicationAsync(world.Cls.Id, world.Exam.AssignmentId, world.Teacher, "Teacher", false, default);
        Assert.Null((await service.GetMyResultsAsync(world.Cls.Id, world.Alice, default))
            .Summary.Cells.Single(c => c.AssignmentId == world.Exam.AssignmentId).ScorePercent);
    }

    [Fact]
    public async Task Student_cannot_read_a_class_they_never_joined()
    {
        var w = new World();
        var service = await w.BuildAsync();
        var ex = await Assert.ThrowsAsync<ClassRuleException>(() => service.GetMyResultsAsync(w.Cls.Id, w.Outsider, default));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Publication_rules_authorise_and_reject_always_visible_assignments()
    {
        var w = new World();
        var service = await w.BuildAsync();
        await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.SetPublicationAsync(w.Cls.Id, w.Exam.AssignmentId, w.OtherTeacher, "Teacher", true, default));
        var notRequired = await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.SetPublicationAsync(w.Cls.Id, w.Practice.AssignmentId, w.Teacher, "Teacher", true, default));
        Assert.Equal(409, notRequired.StatusCode);
        var unknown = await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.SetPublicationAsync(w.Cls.Id, Guid.NewGuid(), w.Teacher, "Teacher", true, default));
        Assert.Equal(404, unknown.StatusCode);

        await service.SetPublicationAsync(w.Cls.Id, w.Exam.AssignmentId, w.Teacher, "Teacher", true, default);
        await service.SetPublicationAsync(w.Cls.Id, w.Exam.AssignmentId, w.Teacher, "Teacher", true, default);
        Assert.Single(w.Db.GradebookPublications);
    }

    [Fact]
    public async Task Student_progress_requires_the_student_to_be_in_the_class()
    {
        var w = new World();
        var service = await w.BuildAsync();
        var ok = await service.GetStudentProgressAsync(w.Cls.Id, w.Alice, w.Teacher, "Teacher", default);
        Assert.Equal("Alice", ok.StudentName);
        Assert.Single(ok.Attendance.History);
        await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.GetStudentProgressAsync(w.Cls.Id, w.Outsider, w.Teacher, "Teacher", default));
        await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.GetStudentProgressAsync(w.Cls.Id, w.Alice, w.OtherTeacher, "Teacher", default));
    }

    [Fact]
    public async Task Invalid_query_options_are_rejected_and_paging_is_clamped()
    {
        var w = new World();
        var service = await w.BuildAsync();
        var queryValidator = new GetGradebookValidator();
        Assert.False(queryValidator.Validate(new GetGradebookQuery(w.Cls.Id, w.Teacher, "Teacher", new(Sort: "password"))).IsValid);
        Assert.False(queryValidator.Validate(new GetGradebookQuery(w.Cls.Id, w.Teacher, "Teacher", new(Filter: "x"))).IsValid);
        Assert.True(queryValidator.Validate(new GetGradebookQuery(w.Cls.Id, w.Teacher, "Teacher", new())).IsValid);
        var exportValidator = new ExportGradebookValidator();
        Assert.False(exportValidator.Validate(new ExportGradebookQuery(w.Cls.Id, w.Teacher, "Teacher", new(Sort: "password"))).IsValid);

        await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(Sort: "password"), default));
        await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(Filter: "x"), default));
        var board = await service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(Page: -4, PageSize: 9999), default);
        Assert.Equal(1, board.Page);
        Assert.Equal(GradebookQueryOptions.MaxPageSize, board.PageSize);
        var paged = await service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(Page: 2, PageSize: 1), default);
        Assert.Single(paged.Rows);
        Assert.Equal(2, paged.Total);
    }

    [Fact]
    public async Task Assessment_outage_surfaces_as_503_instead_of_empty_scores()
    {
        var w = new World();
        var service = await w.BuildAsync();
        w.Assessment.Fail = true;
        var ex = await Assert.ThrowsAsync<ClassRuleException>(() =>
            service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default));
        Assert.Equal(503, ex.StatusCode);
    }

    [Fact]
    public async Task Admin_report_lists_classes_with_search_sort_and_export()
    {
        var w = new World();
        var service = await w.BuildAsync();
        var report = await service.GetReportAsync(null, null, "name", true, 1, 25, default);
        Assert.Equal(2, report.Total);
        Assert.Equal("Toeic 2", report.Rows[0].Name);
        var searched = await service.GetReportAsync("TOEIC-1", null, null, false, 1, 25, default);
        Assert.Equal(w.Cls.Id, Assert.Single(searched.Rows).ClassId);
        Assert.Equal(2, searched.Rows[0].StudentCount);
        await Assert.ThrowsAsync<ClassRuleException>(() => service.GetReportAsync(null, null, "oops", false, 1, 25, default));

        w.Cls.Status = ClassStatus.Deleted;
        await w.Db.SaveChangesAsync();
        Assert.DoesNotContain((await service.GetReportAsync(null, null, null, false, 1, 25, default)).Rows, r => r.ClassId == w.Cls.Id);

        var bytes = await service.ExportReportAsync(null, null, null, false, default);
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes));
        Assert.Equal("TOEIC-2", workbook.Worksheet(1).Cell(2, 1).GetString());
    }

    [Fact]
    public async Task Class_export_is_a_valid_workbook_and_neutralises_formula_injection()
    {
        var w = new World();
        var service = await w.BuildAsync();
        (await w.Db.Students.SingleAsync(s => s.StudentId == w.Alice)).Name = "=HYPERLINK(\"http://evil\")";
        await w.Db.SaveChangesAsync();

        Assert.Equal("'=HYPERLINK(\"http://evil\")", GradebookExporter.Safe("=HYPERLINK(\"http://evil\")"));

        var bytes = await service.ExportGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(Sort: "name"), default);
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes));
        Assert.Equal(["Tổng quan lớp", "Bảng điểm", "Chuyên cần"], workbook.Worksheets.Select(s => s.Name));
        var scores = workbook.Worksheet("Bảng điểm");
        Assert.Equal(3, scores.RowsUsed().Count());
        var nameCells = new[] { scores.Cell(2, 1), scores.Cell(3, 1) };
        var evilCell = Assert.Single(nameCells, c => c.GetString().Contains("HYPERLINK"));
        Assert.False(evilCell.HasFormula);
        Assert.Equal(ClosedXML.Excel.XLDataType.Text, evilCell.DataType);
        Assert.True(string.IsNullOrEmpty(evilCell.FormulaA1));
        Assert.True(evilCell.Style.IncludeQuotePrefix);
        Assert.Equal("Practice 1", scores.Cell(1, 9).GetString());
        Assert.Equal("Quá hạn", scores.Cell(3, 9).GetString());
    }

    [Fact]
    public async Task Mock_source_is_empty_unless_configured_and_scopes_by_class()
    {
        var empty = new MockClassAssignmentSource(new ConfigurationBuilder().Build());
        Assert.Empty(await empty.GetAssignmentsAsync(Guid.NewGuid(), default));

        var classId = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Gradebook:MockAssignments:0:Id"] = Guid.NewGuid().ToString(),
            ["Gradebook:MockAssignments:0:ClassId"] = classId.ToString(),
            ["Gradebook:MockAssignments:0:Title"] = "Only this class",
            ["Gradebook:MockAssignments:0:SourceId"] = Guid.NewGuid().ToString(),
            ["Gradebook:MockAssignments:1:Id"] = Guid.NewGuid().ToString(),
            ["Gradebook:MockAssignments:1:Title"] = "Everyone",
            ["Gradebook:MockAssignments:1:Kind"] = "PracticeSet",
            ["Gradebook:MockAssignments:1:SourceId"] = Guid.NewGuid().ToString(),
            ["Gradebook:MockAssignments:1:RequiresPublication"] = "true"
        }).Build();
        var source = new MockClassAssignmentSource(config);
        Assert.Equal(2, (await source.GetAssignmentsAsync(classId, default)).Count);
        var other = await source.GetAssignmentsAsync(Guid.NewGuid(), default);
        Assert.Equal("Everyone", Assert.Single(other).Title);
        Assert.True(other[0].RequiresPublication);
    }

    [Fact]
    public async Task Classroom_assignment_source_reads_published_assignments_and_sets_publication_requirement()
    {
        await using var db = new ClassroomDbContext(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var classId = Guid.NewGuid();
        var otherClassId = Guid.NewGuid();
        var available = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Unspecified);
        var due = new DateTime(2026, 11, 15, 23, 59, 0, DateTimeKind.Unspecified);

        db.ClassAssignments.AddRange(
            new ClassAssignment
            {
                ClassId = classId,
                Title = "Draft Test",
                Kind = AssignmentKind.Test,
                SourceId = Guid.NewGuid(),
                AvailableFrom = available,
                Status = AssignmentStatus.Draft
            },
            new ClassAssignment
            {
                ClassId = classId,
                Title = "Published Practice",
                Kind = AssignmentKind.PracticeSet,
                SourceId = Guid.NewGuid(),
                AvailableFrom = available,
                DueAt = due,
                Status = AssignmentStatus.Published
            },
            new ClassAssignment
            {
                ClassId = classId,
                Title = "Published Full Test",
                Kind = AssignmentKind.Test,
                SourceId = Guid.NewGuid(),
                AvailableFrom = available,
                DueAt = due.AddDays(2),
                Status = AssignmentStatus.Published
            },
            new ClassAssignment
            {
                ClassId = otherClassId,
                Title = "Other Class Test",
                Kind = AssignmentKind.Test,
                SourceId = Guid.NewGuid(),
                AvailableFrom = available,
                Status = AssignmentStatus.Published
            });
        await db.SaveChangesAsync();

        var source = new ClassroomClassAssignmentSource(new ClassAssignmentRepository(db));
        var items = await source.GetAssignmentsAsync(classId, default);

        Assert.Equal(2, items.Count);
        var practice = Assert.Single(items, a => a.Title == "Published Practice");
        Assert.Equal(AssignmentKind.PracticeSet, practice.Kind);
        Assert.False(practice.RequiresPublication);
        Assert.Equal(DateTimeKind.Utc, practice.AvailableFrom.Kind);
        Assert.Equal(DateTimeKind.Utc, practice.DueAt!.Value.Kind);

        var test = Assert.Single(items, a => a.Title == "Published Full Test");
        Assert.Equal(AssignmentKind.Test, test.Kind);
        Assert.True(test.RequiresPublication);
    }

    [Fact]
    public async Task Withdrawn_student_still_reads_their_own_results_with_name_and_is_excluded_from_class_roster()
    {
        var w = new World();
        var service = await w.BuildAsync(w.PracticeAttempt(w.Bob, 8));
        var enrollment = await w.Db.ClassEnrollments.SingleAsync(e => e.ClassId == w.Cls.Id && e.StudentId == w.Bob);
        enrollment.Status = EnrollmentStatus.Withdrawn;
        enrollment.WithdrawnAt = Now.AddDays(-1);
        await w.Db.SaveChangesAsync();

        var board = await service.GetGradebookAsync(w.Cls.Id, w.Teacher, "Teacher", new(), default);
        Assert.DoesNotContain(board.Rows, r => r.StudentId == w.Bob);
        Assert.Equal(1, board.Summary.StudentCount);

        var mine = await service.GetMyResultsAsync(w.Cls.Id, w.Bob, default);
        Assert.Equal("Bob", mine.StudentName);
        Assert.Equal("bob@x.com", mine.StudentEmail);
        Assert.Equal(80.0, mine.Summary.AveragePercent);
    }
}

public sealed class AssessmentResultsClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastHeaderKey { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastHeaderKey = request.Headers.TryGetValues(AssessmentResultsClient.HeaderName, out var vals)
                ? vals.FirstOrDefault()
                : null;
            return Task.FromResult(respond(request));
        }
    }

    private static AssessmentResultsClient CreateClient(HttpMessageHandler handler, string? baseUrl, string? key) =>
        new(new HttpClient(handler),
            new AssessmentResultsOptions { BaseUrl = baseUrl, InternalApiKey = key },
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AssessmentResultsClient>.Instance);

    [Fact]
    public async Task Sends_internal_api_key_and_deserializes_attempts()
    {
        var attemptId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var testId = Guid.NewGuid();
        var assignmentId = Guid.NewGuid();
        var json = $$"""
            [{
              "attemptId": "{{attemptId}}",
              "userId": "{{userId}}",
              "testId": "{{testId}}",
              "assignmentId": "{{assignmentId}}",
              "status": "Completed",
              "practiceSetId": null,
              "mode": "FullTest",
              "title": "Test 1",
              "startTime": "2026-11-01T00:00:00Z",
              "endTime": "2026-11-01T02:00:00Z",
              "durationSeconds": 7200,
              "totalScore": 850,
              "listeningScore": 430,
              "readingScore": 420,
              "totalCorrect": 170,
              "totalQuestions": 200
            }]
            """;
        var handler = new StubHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        });

        var client = CreateClient(handler, "http://assessment-api:8080", "0ad12edef024d35e9456546e82e1fcfeac16c11f69a34072f446e8d6f96f8c7c");
        var result = await client.GetAttemptsAsync([userId], [new(AssignmentKind.Test, testId, assignmentId)], default);

        Assert.Equal("0ad12edef024d35e9456546e82e1fcfeac16c11f69a34072f446e8d6f96f8c7c", handler.LastHeaderKey);
        Assert.EndsWith("/api/v1/internal/gradebook/attempts", handler.LastRequest!.RequestUri!.ToString());
        var item = Assert.Single(result);
        Assert.Equal(attemptId, item.AttemptId);
        Assert.Equal(850, item.TotalScore);
        Assert.Equal(assignmentId, item.AssignmentId);
    }

    [Fact]
    public async Task Throws_503_when_missing_config_non_2xx_or_network_error()
    {
        var userId = Guid.NewGuid();
        var sources = new[] { new GradebookSourceRef(AssignmentKind.Test, Guid.NewGuid(), Guid.NewGuid()) };

        var unconfigured = CreateClient(new StubHandler(_ => new(System.Net.HttpStatusCode.OK)), null, null);
        Assert.Equal(503, (await Assert.ThrowsAsync<ClassRuleException>(() =>
            unconfigured.GetAttemptsAsync([userId], sources, default))).StatusCode);

        var badStatus = CreateClient(new StubHandler(_ => new(System.Net.HttpStatusCode.Unauthorized)), "http://assessment-api:8080", "k");
        Assert.Equal(503, (await Assert.ThrowsAsync<ClassRuleException>(() =>
            badStatus.GetAttemptsAsync([userId], sources, default))).StatusCode);

        var networkFail = CreateClient(new StubHandler(_ => throw new HttpRequestException("refused")), "http://assessment-api:8080", "k");
        Assert.Equal(503, (await Assert.ThrowsAsync<ClassRuleException>(() =>
            networkFail.GetAttemptsAsync([userId], sources, default))).StatusCode);
    }
}
