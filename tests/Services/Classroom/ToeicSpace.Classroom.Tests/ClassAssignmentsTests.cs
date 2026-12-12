using ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentSubmissionGrade;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.SaveAssignmentFeedback;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFeedback;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentStudentSubmissions;
using ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetGradebookPublication;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetGradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetAdminClassReport;
using ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportGradebook;
using ToeicSpace.Classroom.Infrastructure.Services.Gradebook;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.UploadAssignmentFile;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.SubmitAssignmentFiles;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentFiles;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.DownloadAssignmentFile;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentSubmissionRoster;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyAssignmentSubmissions;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.StartAssignmentAttempt;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentAttemptStatus;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetPracticePool;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Text;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Application;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.ChangeAssignmentStatus;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.UpdateAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;
using ToeicSpace.Classroom.Application.Features.Classes.Commands.SetClassPaused;
using ToeicSpace.Classroom.Application.Features.Classes.Commands.UpdateClassInfo;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Services.Assessment;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassAssignmentsTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task File_grading_preserves_versions_and_publishes_only_the_selected_result()
    {
        await using var fixture = await Fixture.CreateAsync();
        var fileAssignment = await fixture.Send(new CreateAssignmentCommand
        {
            ClassId = fixture.ClassId, ActorId = fixture.TeacherId, Kind = AssignmentKind.FileAssignment,
            Title = "Writing", AvailableFrom = Now.AddHours(-1), DueAt = Now.AddMinutes(-1), CloseAt = Now.AddMinutes(1),
            MaxAttempts = 2, MaxScore = 20, Status = AssignmentStatus.Published
        });
        var test = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);
        fixture.Gradebook.Attempts.Add(new(Guid.NewGuid(), fixture.StudentId, test.SourceId, null, "FullTest",
            "Test", Now, Now.AddMinutes(5), 300, 495, 0, 0, 0, 200, test.Id, "Completed"));
        var assignmentId = fileAssignment.Id;
        var student = fixture.StudentId;
        var teacher = fixture.TeacherId;
        var cls = fixture.ClassId;
        var gradebook = new GetGradebookQuery(cls, teacher, "Teacher", new());
        var myResults = new GetMyClassResultsQuery(cls, student);
        var history = new GetMyAssignmentSubmissionsQuery(cls, assignmentId, student);
        var staffHistory = new GetAssignmentStudentSubmissionsQuery(cls, assignmentId, student, teacher, false);

        async Task<AssignmentSubmissionDto> SubmitAsync()
        {
            await using var data = new MemoryStream([1, 2, 3]);
            var file = await fixture.Send(new UploadAssignmentFileCommand(cls, assignmentId, student, false, false,
                "work.pdf", "application/pdf", 3, data));
            return await fixture.Send(new SubmitAssignmentFilesCommand(cls, assignmentId, student, Guid.NewGuid(), [file.Id]));
        }

        var first = await SubmitAsync();
        var ungraded = (await fixture.Send(gradebook)).Rows.Single().Cells.Single(c => c.AssignmentId == assignmentId);
        Assert.Equal(CellStatus.Submitted, ungraded.Status);
        Assert.True(ungraded.IsLate);
        Assert.Null(ungraded.ScorePercent);

        var firstGrade = new SaveAssignmentSubmissionGradeCommand(cls, assignmentId, student, first.Id, teacher, false,
            0, "Please add more examples.", true);
        foreach (var invalid in new[] { -1m, 20.01m, 1.111m })
            Assert.Equal("invalid_assignment_score", (await Assert.ThrowsAsync<ClassRuleException>(() =>
                fixture.Send(firstGrade with { Score = invalid }))).Code);

        Assert.Equal("submission_not_found", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(firstGrade with { StudentId = Guid.NewGuid() }))).Code);
        await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(firstGrade with { Actor = Guid.NewGuid() }));

        var zero = await fixture.Send(firstGrade);
        Assert.Equal(0m, zero.Submission.Grade!.Score);
        Assert.Equal(teacher, zero.Submission.Grade.GradedBy);
        Assert.Equal(first.SubmittedAt, zero.Submission.SubmittedAt);
        Assert.Equal(first.Id, zero.EffectiveSubmissionId);
        var second = await SubmitAsync();
        var staffVersions = await fixture.Send(staffHistory);
        Assert.Null(staffVersions.Single(v => v.Id == second.Id).Grade);
        Assert.Equal(0m, staffVersions.Single(v => v.Id == first.Id).Grade!.Score);
        var before = (await fixture.Send(gradebook)).Rows.Single().Cells.Single(c => c.AssignmentId == assignmentId);
        Assert.Equal(second.Id, before.LatestSubmissionId);
        Assert.False(before.LatestIsGraded);
        Assert.Equal(first.Id, before.EffectiveSubmissionId);
        Assert.Equal(0d, before.ScorePercent);
        Assert.All((await fixture.Send(history)).Versions, v => Assert.Null(v.Grade));
        Assert.Null((await fixture.Send(myResults)).Summary.Cells.Single(c => c.AssignmentId == assignmentId).ScorePercent);
        Assert.DoesNotContain(fixture.ActivityEvents(), e => e.Activity == LmsActivity.GradePublished);

        fixture.Clock.Current = Now.AddMinutes(2);
        var secondGrade = firstGrade with { SubmissionId = second.Id, Score = 20, SelectEffective = false, Feedback = "Well done" };
        Assert.Equal(first.Id, (await fixture.Send(secondGrade)).EffectiveSubmissionId);
        Assert.Equal(second.Id, (await fixture.Send(secondGrade with { SelectEffective = true })).EffectiveSubmissionId);
        await fixture.Send(firstGrade with { Score = 8, SelectEffective = false });
        Assert.Equal(8m, (await fixture.Send(staffHistory)).Single(v => v.Id == first.Id).Grade!.Score);
        var publish = new SetGradebookPublicationCommand(cls, assignmentId, teacher, "Teacher", true);
        await fixture.Send(publish);
        await fixture.Send(publish);
        var notice = Assert.Single(fixture.ActivityEvents(), x => x.Activity == LmsActivity.GradePublished);
        Assert.Equal(student, Assert.Single(notice.RecipientIds));
        Assert.Contains(assignmentId.ToString(), notice.NavigationPath);

        var published = await fixture.Send(history);
        Assert.Equal(second.Id, published.EffectiveSubmissionId);
        Assert.Null(published.Versions.Single(v => v.Id == first.Id).Grade);
        Assert.Equal("Well done", published.Versions.Single(v => v.Id == second.Id).Grade!.Feedback!.Text);
        Assert.Equal("assignment_grade_published", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(secondGrade with { Score = 19 }))).Code);

        var board = await fixture.Send(gradebook);
        Assert.Equal(75d, board.Summary.AveragePercent);
        Assert.Equal(2, board.Rows.Single().Completed);
        Assert.Equal(100d, (await fixture.Send(myResults)).Summary.AveragePercent);
        Assert.Equal(75d, (await fixture.Send(new GetAdminClassReportQuery(null, null, null, false))).Rows.Single().AveragePercent);
        var export = await fixture.Send(new ExportGradebookQuery(cls, teacher, "Teacher", new()));
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(export));
        Assert.Contains(workbook.Worksheet("Bảng điểm").Row(2).CellsUsed(),
            cell => cell.TryGetValue<double>(out var value) && value == 100d);
        Assert.All(fixture.Gradebook.Sources, source => Assert.Equal(test.Id, source.AssignmentId));

        await fixture.Send(publish with { Published = false });
        Assert.All((await fixture.Send(history)).Versions, v => Assert.Null(v.Grade));
        Assert.Equal(20m, (await fixture.Send(staffHistory)).Single(v => v.Id == second.Id).Grade!.Score);
    }

    [Fact]
    public async Task Practice_feedback_is_visible_immediately_and_retries_do_not_duplicate_notifications()
    {
        await using var fixture = await Fixture.CreateAsync();
        var practice = await fixture.Send(new CreateAssignmentCommand
        {
            ClassId = fixture.ClassId, ActorId = fixture.TeacherId, Title = "Practice",
            Kind = AssignmentKind.PracticeSet, Practice = new PracticeDrawInput(5, null, 5),
            AvailableFrom = Now.AddHours(-1), Status = AssignmentStatus.Published
        });
        var save = new SaveAssignmentFeedbackCommand(fixture.ClassId, practice.Id, fixture.StudentId, fixture.TeacherId,
            false, "Read the question carefully.");
        await fixture.Send(save);
        await fixture.Send(save);
        await fixture.Send(save with { Text = "Read all the options." });
        var note = await fixture.Send(new GetAssignmentFeedbackQuery(fixture.ClassId, practice.Id, fixture.StudentId,
            fixture.StudentId, false, false));
        Assert.Equal("Read all the options.", note!.Text);
        var notification = Assert.Single(fixture.ActivityEvents(), e => e.Activity == LmsActivity.AssignmentFeedbackPublished);
        Assert.Equal(fixture.StudentId, Assert.Single(notification.RecipientIds));
        Assert.DoesNotContain(save.Text!, notification.Detail);
    }

    [Fact]
    public async Task Assessment_feedback_is_private_and_follows_publication()
    {
        await using var fixture = await Fixture.CreateAsync();
        var test = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);
        var save = new SaveAssignmentFeedbackCommand(fixture.ClassId, test.Id, fixture.StudentId, fixture.TeacherId, false,
            "Review question 12.");
        var mine = new GetAssignmentFeedbackQuery(fixture.ClassId, test.Id, fixture.StudentId, fixture.StudentId, false, false);
        Assert.Equal(fixture.TeacherId, (await fixture.Send(save))!.AuthorId);
        Assert.Null(await fixture.Send(mine));
        var publication = new SetGradebookPublicationCommand(fixture.ClassId, test.Id, fixture.TeacherId, "Teacher", true);
        await fixture.Send(publication);
        Assert.Equal(save.Text, (await fixture.Send(mine))!.Text);
        await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(mine with { Actor = Guid.NewGuid() }));
        await fixture.Send(publication with { Published = false });
        fixture.Clock.Current = Now.AddHours(1);
        var updated = await fixture.Send(save with { Text = "Updated feedback." });
        Assert.Equal(Now.AddHours(1), updated!.UpdatedAt);
        Assert.Null(await fixture.Send(mine));
    }

    [Fact]
    public async Task File_assignment_versions_are_private_idempotent_and_subject_to_live_closing()
    {
        await using var fixture = await Fixture.CreateAsync();
        var draft = await fixture.Send(new CreateAssignmentCommand
        {
            ClassId = fixture.ClassId, ActorId = fixture.TeacherId, Kind = AssignmentKind.FileAssignment,
            Title = "Workbook", AvailableFrom = Now.AddHours(-1), DueAt = Now.AddMinutes(5),
            CloseAt = Now.AddMinutes(20), MaxAttempts = 2, MaxScore = 20
        });
        Assert.Null(draft.SourceId);
        Assert.Equal(20, draft.MaxScore);
        await using var content = new MemoryStream([1, 2, 3]);
        Task<AssignmentFileDto> Upload(bool staff, string name = "work.pdf", string type = "application/pdf") =>
            fixture.Send(new UploadAssignmentFileCommand(fixture.ClassId, draft.Id,
                staff ? fixture.TeacherId : fixture.StudentId, staff, false, name, type, 3, content));
        var lesson = await Upload(true, "instructions.docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        await Upload(true);
        Assert.Equal(2, (await fixture.Send(new GetAssignmentFilesQuery(
            fixture.ClassId, draft.Id, fixture.TeacherId, true, false))).Count);
        await Assert.ThrowsAsync<ClassRuleException>(() => Upload(false));

        await fixture.Send(new ChangeAssignmentStatusCommand
        {
            ClassId = fixture.ClassId, AssignmentId = draft.Id, ActorId = fixture.TeacherId,
            Status = AssignmentStatus.Published
        });
        Assert.Equal("https://example.test/download", await fixture.Send(new DownloadAssignmentFileQuery(
            fixture.ClassId, draft.Id, lesson.Id, fixture.StudentId, false, false)));
        var firstFile = await Upload(false);
        var pending = await fixture.Send(new GetMyAssignmentSubmissionsQuery(fixture.ClassId, draft.Id, fixture.StudentId));
        Assert.Empty(pending.Versions);
        Assert.Equal(0, pending.UsedAttempts);

        var request = new SubmitAssignmentFilesCommand(fixture.ClassId, draft.Id, fixture.StudentId, Guid.NewGuid(), [firstFile.Id]);
        await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(request with { FileIds = [lesson.Id] }));
        var first = await fixture.Send(request);
        Assert.Equal("Submitted", first.Status);
        Assert.Equal(first.Id, (await fixture.Send(request)).Id);
        fixture.Clock.Current = Now.AddMinutes(10);
        var secondFile = await Upload(false);
        var thirdFile = await Upload(false);
        var second = await fixture.Send(request with { RequestId = Guid.NewGuid(), FileIds = [secondFile.Id] });
        Assert.Equal(2, second.Version);
        Assert.Equal("Late", second.Status);
        Assert.Equal("assignment_submission_limit_reached", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(request with { RequestId = Guid.NewGuid(), FileIds = [thirdFile.Id] }))).Code);
        Assert.Equal("https://example.test/download", await fixture.Send(new DownloadAssignmentFileQuery(
            fixture.ClassId, draft.Id, secondFile.Id, fixture.TeacherId, true, false)));
        await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(new DownloadAssignmentFileQuery(
            fixture.ClassId, draft.Id, secondFile.Id, Guid.NewGuid(), false, false)));
        await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(new GetAssignmentSubmissionRosterQuery(
            fixture.ClassId, draft.Id, Guid.NewGuid(), false, 1, 25)));

        await fixture.Send(new UpdateAssignmentCommand
        {
            ClassId = fixture.ClassId, AssignmentId = draft.Id, ActorId = fixture.TeacherId,
            Title = draft.Title, Kind = draft.Kind, AvailableFrom = draft.AvailableFrom,
            DueAt = draft.DueAt, CloseAt = Now.AddMinutes(10), MaxAttempts = 3
        });
        Assert.Equal("assignment_closed", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(request with { RequestId = Guid.NewGuid(), FileIds = [thirdFile.Id] }))).Code);
        Assert.Equal("assignment_closed", (await Assert.ThrowsAsync<ClassRuleException>(() => Upload(false))).Code);
        Assert.Equal(first.Id, (await fixture.Send(request)).Id);
        var history = await fixture.Send(new GetMyAssignmentSubmissionsQuery(fixture.ClassId, draft.Id, fixture.StudentId));
        Assert.Equal([second.Id, first.Id], history.Versions.Select(x => x.Id));
        Assert.False(history.CanSubmit);
        var student = Assert.Single(await fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId)));
        Assert.Equal("Closed", student.Availability);
        Assert.True(student.HasSubmitted);
        var roster = await fixture.Send(new GetAssignmentSubmissionRosterQuery(
            fixture.ClassId, draft.Id, fixture.TeacherId, false, 1, 25));
        Assert.Equal("Late", Assert.Single(roster.Items).Status);
    }

    [Fact]
    public void Closing_window_requires_due_at_and_accepts_the_deadline_boundary()
    {
        ClassAssignment.ValidateWindow(Now, Now.AddMinutes(1), Now.AddMinutes(1));
        ClassAssignment.ValidateWindow(Now, Now.AddMinutes(1));
        Assert.Throws<ClassRuleException>(() => ClassAssignment.ValidateWindow(Now, null, Now.AddMinutes(1)));
        Assert.Throws<ClassRuleException>(() => ClassAssignment.ValidateWindow(Now, Now.AddMinutes(2), Now.AddMinutes(1)));
    }

    [Fact]
    public async Task Student_assignments_report_submissions_in_one_batch_and_never_fabricate_status_on_failure()
    {
        await using var fixture = await Fixture.CreateAsync();
        var submitted = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);
        var unsubmitted = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);
        var attempt = new AssessmentAttempt(Guid.NewGuid(), fixture.StudentId, submitted.SourceId, null,
            "FullTest", "Test", Now, Now.AddMinutes(5), 300, 495, 0, 0, 0, 200, submitted.Id, "Completed");
        fixture.Gradebook.Attempts.AddRange([attempt,
            attempt with { AssignmentId = null },
            attempt with { AssignmentId = unsubmitted.Id, Status = "Abandoned" }]);

        var result = await fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId));
        Assert.True(result.Single(x => x.Id == submitted.Id).HasSubmitted);
        Assert.False(result.Single(x => x.Id == unsubmitted.Id).HasSubmitted);
        Assert.Equal(1, fixture.Gradebook.Calls);

        fixture.Gradebook.Fail = true;
        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId)));
        Assert.Equal(503, error.StatusCode);
    }

    [Fact]
    public async Task Assignment_start_uses_server_owned_context_and_late_work_stays_open()
    {
        await using var fixture = await Fixture.CreateAsync();
        var open = await fixture.CreateAsync(fixture.TeacherId, Now.AddDays(-2), Now.AddDays(-1),
            AssignmentStatus.Published, maxAttempts: 2);
        var draft = await fixture.CreateAsync(fixture.TeacherId);
        var future = await fixture.CreateAsync(fixture.TeacherId, Now.AddDays(1), Now.AddDays(2),
            AssignmentStatus.Published);
        Assert.Equal(2, open.MaxAttempts);

        var usage = await fixture.Send(new GetAssignmentAttemptStatusQuery(fixture.StudentId, fixture.ClassId, open.Id));
        Assert.Equal(1, usage.RemainingAttempts);
        Assert.True(usage.CanResume);
        Assert.False(usage.CanStart);

        foreach (var command in new[]
        {
            new StartAssignmentAttemptCommand(Guid.NewGuid(), fixture.ClassId, open.Id),
            new StartAssignmentAttemptCommand(fixture.StudentId, fixture.ClassId, draft.Id),
            new StartAssignmentAttemptCommand(fixture.StudentId, fixture.ClassId, future.Id),
            new StartAssignmentAttemptCommand(fixture.StudentId, fixture.ClassId, Guid.NewGuid())
        })
            await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(command));

        Assert.Empty(fixture.Attempts.Starts);
        await fixture.Send(new StartAssignmentAttemptCommand(fixture.StudentId, fixture.ClassId, open.Id));
        var call = Assert.Single(fixture.Attempts.Starts);
        Assert.Equal((open.Id, fixture.StudentId, open.SourceId, (int?)2), call);
    }

    [Fact]
    public async Task Teacher_creates_assignment_with_source_snapshot_and_students_see_it_once_published()
    {
        await using var fixture = await Fixture.CreateAsync();

        var created = await fixture.CreateAsync(fixture.TeacherId);
        Assert.Equal(AssignmentStatus.Draft, created.Status);
        Assert.Equal("ETS 2024 Test 1", created.SourceTitle);
        Assert.Equal(200, created.QuestionCount);
        Assert.Equal(DateTimeKind.Utc, created.AvailableFrom.Kind);
        Assert.Empty(await fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId)));

        await fixture.Send(new ChangeAssignmentStatusCommand
        {
            Status = AssignmentStatus.Published, ClassId = fixture.ClassId, AssignmentId = created.Id,
            ActorId = fixture.TeacherId
        });

        var visible = Assert.Single(await fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId)));
        Assert.True(visible.IsOpen);
        var notice = Assert.Single(fixture.ActivityEvents(), e => e.Activity == LmsActivity.AssignmentPublished);
        Assert.Equal([fixture.StudentId], notice.RecipientIds);
        Assert.Equal(fixture.ClassId, notice.RelatedEntityId);
    }

    [Fact]
    public async Task Teacher_of_another_class_cannot_manage_or_read_assignments()
    {
        await using var fixture = await Fixture.CreateAsync();

        var create = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.CreateAsync(Guid.NewGuid()));
        Assert.Equal(403, create.StatusCode);
        var list = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetClassAssignmentsQuery(fixture.ClassId, Guid.NewGuid(), false)));
        Assert.Equal("forbidden_class", list.Code);
    }

    [Fact]
    public async Task Unpublished_or_missing_source_is_rejected()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Catalog.Published = false;

        var error = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.CreateAsync(fixture.TeacherId));
        Assert.Equal("assignment_source_unavailable", error.Code);
    }

    [Fact]
    public async Task Due_date_must_follow_the_available_date()
    {
        await using var fixture = await Fixture.CreateAsync();

        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.CreateAsync(fixture.TeacherId, Now.AddDays(2), Now.AddDays(1)));
        Assert.Equal("validation_error", error.Code);
    }

    [Fact]
    public async Task Source_of_a_published_assignment_is_locked()
    {
        await using var fixture = await Fixture.CreateAsync();
        var created = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);

        var error = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(new UpdateAssignmentCommand
        {
            Title = created.Title, Kind = AssignmentKind.PracticeSet, SourceId = Guid.NewGuid(),
            AvailableFrom = created.AvailableFrom, DueAt = created.DueAt,
            ClassId = fixture.ClassId, AssignmentId = created.Id, ActorId = fixture.TeacherId
        }));
        Assert.Equal("assignment_source_locked", error.Code);
    }

    [Fact]
    public async Task Launch_url_requires_enrollment_and_an_open_assignment()
    {
        await using var fixture = await Fixture.CreateAsync();
        var open = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);
        var later = await fixture.CreateAsync(fixture.TeacherId, Now.AddDays(1), Now.AddDays(3), AssignmentStatus.Published);

        var launch = await fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, open.Id));
        Assert.Equal($"/my-classes/{fixture.ClassId:D}?assignmentId={open.Id:D}", launch.Url);

        var notOpen = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, later.Id)));
        Assert.Equal("assignment_not_open", notOpen.Code);

        var outsider = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(Guid.NewGuid(), fixture.ClassId, open.Id)));
        Assert.Equal(404, outsider.StatusCode);
    }

    [Fact]
    public async Task Launch_rejects_an_assignment_id_from_another_class()
    {
        await using var fixture = await Fixture.CreateAsync();
        var foreignAssignment = await fixture.SeedForeignAssignmentAsync();
        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, foreignAssignment)));

        Assert.Equal(404, error.StatusCode);
    }

    [Fact]
    public async Task Teacher_pauses_their_class_which_blocks_new_work_and_attempts_until_resumed()
    {
        await using var fixture = await Fixture.CreateAsync();
        var open = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);

        var paused = await fixture.Send(new SetClassPausedCommand(fixture.ClassId, fixture.TeacherId, false, true));
        Assert.Equal(ClassStatus.Paused, paused.Class.Status);
        Assert.Equal("invalid_state",
            (await Assert.ThrowsAsync<ClassRuleException>(() => fixture.CreateAsync(fixture.TeacherId))).Code);
        Assert.Equal("assignment_not_open", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, open.Id)))).Code);
        Assert.Equal(409, (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new SetClassPausedCommand(fixture.ClassId, fixture.TeacherId, false, true)))).StatusCode);
        Assert.Contains(fixture.ActivityEvents(), e => e.Activity == LmsActivity.ClassPaused);

        var resumed = await fixture.Send(new SetClassPausedCommand(fixture.ClassId, fixture.TeacherId, false, false));
        Assert.Equal(ClassStatus.Active, resumed.Class.Status);
        Assert.NotNull(await fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, open.Id)));
    }

    [Fact]
    public async Task Teacher_renames_their_class_but_not_another_teachers_class()
    {
        await using var fixture = await Fixture.CreateAsync();

        var updated = await fixture.Send(new UpdateClassInfoCommand
        {
            Name = "  TOEIC 650+ tối T2-T4 ", Description = "Lớp buổi tối",
            ClassId = fixture.ClassId, ActorId = fixture.TeacherId
        });
        Assert.Equal(("TOEIC 650+ tối T2-T4", "TOEIC-650"), (updated.Class.Name, updated.Class.Code));

        var stranger = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(
            new SetClassPausedCommand(fixture.ClassId, Guid.NewGuid(), false, true)));
        Assert.Equal(403, stranger.StatusCode);
    }

    [Fact]
    public async Task Practice_is_drawn_from_questions_the_class_has_not_been_given()
    {
        await using var fixture = await Fixture.CreateAsync();
        CreateAssignmentCommand Practice(int count) => new()
        {
            Title = "Luyện Part 5", Kind = AssignmentKind.PracticeSet, AvailableFrom = Now,
            Practice = new PracticeDrawInput(5, [2, 3], count), ClassId = fixture.ClassId, ActorId = fixture.TeacherId
        };

        var first = await fixture.Send(Practice(20));
        await fixture.CreateAsync(fixture.TeacherId);
        var second = await fixture.Send(Practice(30));

        Assert.Equal((AssignmentKind.PracticeSet, 30), (second.Kind, second.QuestionCount));
        Assert.Empty(fixture.Catalog.Draws[0]);
        Assert.Equal([first.SourceId!.Value], fixture.Catalog.Draws[1]);

        await fixture.Send(new GetPracticePoolQuery(fixture.ClassId, 5, [3], fixture.TeacherId, false));
        var expectedExcluded = new[] { first.SourceId!.Value, second.SourceId!.Value };
        Assert.Equal(expectedExcluded.Order(), fixture.Catalog.PoolExcluded.Order());

        // Assessment draws 5-200 questions.
        foreach (var count in new[] { 3, 201 })
            Assert.Equal("validation_error", (await Assert.ThrowsAsync<ClassRuleException>(() =>
                fixture.Send(Practice(count)))).Code);
        Assert.Equal("validation_error", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new CreateAssignmentCommand
            {
                Title = "Luyện", Kind = AssignmentKind.PracticeSet, AvailableFrom = Now,
                ClassId = fixture.ClassId, ActorId = fixture.TeacherId
            }))).Code);
    }

    [Fact]
    public async Task A_drawn_practice_keeps_its_questions()
    {
        await using var fixture = await Fixture.CreateAsync();
        var draft = await fixture.Send(new CreateAssignmentCommand
        {
            Title = "Luyện Part 6", Kind = AssignmentKind.PracticeSet, AvailableFrom = Now,
            Practice = new PracticeDrawInput(6, null, 10), ClassId = fixture.ClassId, ActorId = fixture.TeacherId
        });

        var renamed = await fixture.Send(new UpdateAssignmentCommand
        {
            Title = "Luyện Part 6 tuần 2", Kind = draft.Kind, SourceId = draft.SourceId, AvailableFrom = Now,
            ClassId = fixture.ClassId, AssignmentId = draft.Id, ActorId = fixture.TeacherId
        });
        Assert.Equal(("Luyện Part 6 tuần 2", draft.SourceId), (renamed.Title, renamed.SourceId));

        var swap = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(new UpdateAssignmentCommand
        {
            Title = draft.Title, Kind = AssignmentKind.PracticeSet, SourceId = Guid.NewGuid(), AvailableFrom = Now,
            ClassId = fixture.ClassId, AssignmentId = draft.Id, ActorId = fixture.TeacherId
        }));
        Assert.Equal("practice_redraw_required", swap.Code);
    }

    [Fact]
    public void Without_a_practice_app_the_launch_link_is_an_lms_path()
    {
        var links = new PracticeAppLinks(Options.Create(new PracticeAppOptions()));
        var id = Guid.NewGuid();
        Assert.Equal($"/practice/tests/{id:D}/exam", links.Launch(AssignmentKind.Test, id));
        Assert.Equal($"/practice/parts/{id:D}", links.Launch(AssignmentKind.PracticeSet, id));
    }

    [Fact]
    public async Task Catalog_client_reads_tests_and_practice_sets_and_treats_404_as_unpublished()
    {
        var id = Guid.NewGuid();
        var test = Client(HttpStatusCode.OK, $$"""{"id":"{{id}}","title":" Test A ","questionCount":200,"durationMinutes":120}""");
        var set = Client(HttpStatusCode.OK, $$"""{"id":"{{id}}","title":"Part 5","items":[{},{},{}],"durationMinutes":15}""");
        var missing = Client(HttpStatusCode.NotFound, "");

        Assert.Equal(new AssessmentSourceDto(AssignmentKind.Test, id, "Test A", 200, 120),
            await test.GetPublishedSourceAsync(AssignmentKind.Test, id, default));
        Assert.Equal(3, (await set.GetPublishedSourceAsync(AssignmentKind.PracticeSet, id, default))!.QuestionCount);
        Assert.Null(await missing.GetPublishedSourceAsync(AssignmentKind.Test, id, default));

        var down = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Client(HttpStatusCode.InternalServerError, "").GetPublishedSourceAsync(AssignmentKind.Test, id, default));
        Assert.Equal(503, down.StatusCode);
    }

    [Fact]
    public async Task Catalog_client_draws_as_the_teacher_and_reports_a_short_pool()
    {
        var id = Guid.NewGuid();
        var handler = new StubHandler(HttpStatusCode.Created,
            $$"""{"id":"{{id}}","title":"Luyện Part 5","items":[{},{}],"durationMinutes":2}""");
        var drawn = await Client(handler, "Bearer teacher-token")
            .DrawPracticeSetAsync("Luyện Part 5", new PracticeDrawInput(5, [2], 5), [Guid.NewGuid()], default);

        Assert.Equal(new AssessmentSourceDto(AssignmentKind.PracticeSet, id, "Luyện Part 5", 2, 2), drawn);
        Assert.Equal("http://assessment-api:8080/api/v1/practice-sets/draws", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer teacher-token", handler.Request.Headers.Authorization!.ToString());
        Assert.Contains("\"part\":\"Part5\"", handler.Body);

        var pool = await Client(HttpStatusCode.OK, """{"available":12,"levels":[{"level":2,"targetScore":550,"available":7}]}""")
            .GetPracticePoolAsync(5, [2], [], default);
        Assert.Equal((12, 7), (pool.Available, pool.Levels[0].Available));

        var shortPool = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Client(HttpStatusCode.Conflict, """{"code":"practice_pool_short"}""")
                .DrawPracticeSetAsync("x", new PracticeDrawInput(5, null, 50), [], default));
        Assert.Equal(("practice_pool_short", 409), (shortPool.Code, shortPool.StatusCode));
    }

    private static AssessmentCatalogClient Client(HttpStatusCode status, string body) =>
        Client(new StubHandler(status, body));

    private static AssessmentCatalogClient Client(StubHandler handler, string? authorization = null)
    {
        var context = new DefaultHttpContext();
        if (authorization is not null) context.Request.Headers.Authorization = authorization;
        return new(new HttpClient(handler),
            Options.Create(new AssessmentOptions { BaseUrl = "http://assessment-api:8080/" }),
            new HttpContextAccessor { HttpContext = context },
            NullLogger<AssessmentCatalogClient>.Instance);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class FakeAttempts : IAssessmentAssignmentAttemptsClient
    {
        public List<(Guid Id, Guid StudentId, Guid? SourceId, int? MaxAttempts)> Starts { get; } = [];

        public Task<Guid> StartAsync(ClassAssignment assignment, Guid studentId, CancellationToken ct)
        {
            Starts.Add((assignment.Id, studentId, assignment.SourceId, assignment.MaxAttempts));
            return Task.FromResult(Guid.NewGuid());
        }

        public Task<AssignmentAttemptUsage> GetUsageAsync(Guid assignmentId, Guid studentId, CancellationToken ct) =>
            Task.FromResult(new AssignmentAttemptUsage(1, Guid.NewGuid()));
    }

    private sealed class FakeGradebookResults : IAssessmentResultsClient
    {
        public List<AssessmentAttempt> Attempts { get; } = [];
        public List<GradebookSourceRef> Sources { get; } = [];
        public bool Fail { get; set; }
        public int Calls { get; private set; }

        public Task<IReadOnlyList<AssessmentAttempt>> GetAttemptsAsync(IReadOnlyCollection<Guid> userIds,
            IReadOnlyCollection<GradebookSourceRef> sources, CancellationToken ct)
        {
            Calls++;
            Sources.AddRange(sources);
            if (Fail) throw new ClassRuleException("assessment_unavailable", "down", 503);
            return Task.FromResult<IReadOnlyList<AssessmentAttempt>>(Attempts);
        }
    }

    private sealed class FakeCatalog : IAssessmentCatalogClient
    {
        public Guid SourceId { get; } = Guid.NewGuid();
        public bool Published { get; set; } = true;

        public List<IReadOnlyCollection<Guid>> Draws { get; } = [];
        public IReadOnlyCollection<Guid> PoolExcluded { get; private set; } = [];

        public Task<AssessmentSourceDto?> GetPublishedSourceAsync(AssignmentKind kind, Guid sourceId, CancellationToken ct) =>
            Task.FromResult(Published ? new AssessmentSourceDto(kind, sourceId, "ETS 2024 Test 1", 200, 120) : null);

        public Task<PracticePoolDto> GetPracticePoolAsync(int part, IReadOnlyList<int> levels,
            IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
        {
            PoolExcluded = usedSetIds.ToList();
            return Task.FromResult(new PracticePoolDto(100, []));
        }

        public Task<AssessmentSourceDto> DrawPracticeSetAsync(string title, PracticeDrawInput draw,
            IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
        {
            Draws.Add(usedSetIds.ToList());
            return Task.FromResult(new AssessmentSourceDto(AssignmentKind.PracticeSet, Guid.NewGuid(), title, draw.Count, 15));
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = Now;
        public override DateTimeOffset GetUtcNow() => Current;
    }

    private sealed class AssignmentStorage : IObjectStorageService
    {
        public Task UploadAsync(string objectKey, Stream content, string contentType, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<string> GenerateUploadUrlAsync(string objectKey, string contentType, TimeSpan expiration,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string> GenerateReadUrlAsync(string objectKey, TimeSpan expiration,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string> GenerateDownloadUrlAsync(string objectKey, string fileName, TimeSpan expiration,
            CancellationToken cancellationToken = default) => Task.FromResult("https://example.test/download");
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly AsyncServiceScope scope;

        private Fixture(ServiceProvider provider, FakeCatalog catalog)
        {
            this.provider = provider;
            Catalog = catalog;
            scope = provider.CreateAsyncScope();
        }

        public Guid ClassId { get; } = Guid.NewGuid();
        public Guid TeacherId { get; } = Guid.NewGuid();
        public Guid StudentId { get; } = Guid.NewGuid();

        /// <summary>The instance the handlers resolve.</summary>
        public FakeCatalog Catalog { get; }
        public FixedClock Clock => (FixedClock)scope.ServiceProvider.GetRequiredService<TimeProvider>();
        public FakeGradebookResults Gradebook => scope.ServiceProvider.GetRequiredService<FakeGradebookResults>();
        public FakeAttempts Attempts => scope.ServiceProvider.GetRequiredService<FakeAttempts>();

        private ClassroomDbContext Db => scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();

        public static async Task<Fixture> CreateAsync()
        {
            var services = new ServiceCollection();
            var catalog = new FakeCatalog();
            services.AddLogging();
            services.AddApplicationServices();
            services.AddDbContext<ClassroomDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
            services.AddScoped<IClassRepository, ClassRepository>();
            services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
            services.AddScoped<ITeacherReadRepository, TeacherReadRepository>();
            services.AddScoped<IStudentReadRepository, StudentReadRepository>();
            services.AddScoped<IClassAssignmentRepository, ClassAssignmentRepository>();
            services.AddScoped<IAssignmentWorkRepository, AssignmentWorkRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddSingleton<IAssessmentCatalogClient>(catalog);
            services.AddSingleton<FakeGradebookResults>();
            services.AddSingleton<IAssessmentResultsClient>(sp => sp.GetRequiredService<FakeGradebookResults>());
            services.AddSingleton<FakeAttempts>();
            services.AddSingleton<IAssessmentAssignmentAttemptsClient>(sp => sp.GetRequiredService<FakeAttempts>());
            services.AddSingleton<IPracticeAppLinks>(new PracticeAppLinks(
                Options.Create(new PracticeAppOptions { BaseUrl = "https://practice.example.test/" })));
            services.AddSingleton<TimeProvider>(new FixedClock());
            services.AddSingleton<IObjectStorageService, AssignmentStorage>();
            services.AddScoped<IGradebookDataReader, GradebookDataReader>();
            services.AddScoped<IClassAssignmentSource, ClassroomClassAssignmentSource>();
            services.AddScoped<IGradebookPublicationRepository, GradebookPublicationRepository>();
            services.AddSingleton<IGradebookExporter, GradebookExporter>();

            var fixture = new Fixture(services.BuildServiceProvider(), catalog);
            await fixture.SeedAsync();
            return fixture;
        }

        private async Task SeedAsync()
        {
            Db.Classes.Add(new Class
            {
                Id = ClassId, Code = "TOEIC-650", Name = "TOEIC 650+", Status = ClassStatus.Active,
                StartDate = new DateOnly(2026, 11, 1), EndDate = new DateOnly(2027, 1, 31),
                CreatedAt = Now, UpdatedAt = Now
            });
            Db.ClassInstructors.Add(new ClassInstructor { ClassId = ClassId, TeacherId = TeacherId, AssignedAt = Now });
            // Resuming re-runs the activation checks, which read the synchronized teacher.
            Db.Teachers.Add(new TeacherReadModel
            {
                TeacherId = TeacherId, Name = "Giáo viên", Email = "teacher@demo.test", Role = "Teacher",
                Status = "Active", IsEligible = true, Version = 1, SynchronizedAt = Now
            });
            Db.Students.Add(new StudentReadModel
            {
                StudentId = StudentId, Name = "Student", Email = "student@demo.test", Role = "User", Status = "Active"
            });
            Db.ClassEnrollments.Add(new ClassEnrollment { ClassId = ClassId, StudentId = StudentId, EnrolledAt = Now });
            Db.SuppressActivityEvents = true;
            await Db.SaveChangesAsync();
            Db.SuppressActivityEvents = false;
        }

        public async Task<Guid> SeedForeignAssignmentAsync()
        {
            var otherClass = new Class { Code = "FOREIGN", Name = "Other classroom", Status = ClassStatus.Active };
            var assignment = new ClassAssignment
            {
                ClassId = otherClass.Id, Title = "Other assignment", Kind = AssignmentKind.Test,
                SourceId = Catalog.SourceId, AvailableFrom = Now.AddHours(-1), Status = AssignmentStatus.Published
            };
            Db.Classes.Add(otherClass);
            Db.Set<ClassAssignment>().Add(assignment);
            await Db.SaveChangesAsync();
            return assignment.Id;
        }

        public Task<ClassAssignmentDto> CreateAsync(Guid actorId, DateTime? availableFrom = null, DateTime? dueAt = null,
            AssignmentStatus status = AssignmentStatus.Draft, int? maxAttempts = null) =>
            Send(new CreateAssignmentCommand
            {
                Title = "Bài tập tuần 1", Kind = AssignmentKind.Test, SourceId = Catalog.SourceId,
                AvailableFrom = availableFrom ?? Now.AddHours(-1), DueAt = dueAt ?? Now.AddDays(7), Status = status,
                MaxAttempts = maxAttempts,
                ClassId = ClassId, ActorId = actorId
            });

        public Task<T> Send<T>(IRequest<T> request) => scope.ServiceProvider.GetRequiredService<ISender>().Send(request);

        public Task Send(IRequest request) => scope.ServiceProvider.GetRequiredService<ISender>().Send(request);

        public IReadOnlyList<LmsActivityIntegrationEvent> ActivityEvents() =>
            Db.Set<LmsOutboxMessage>().AsNoTracking().AsEnumerable()
                .Where(x => x.Contract == nameof(LmsActivityIntegrationEvent))
                .Select(x => JsonSerializer.Deserialize<LmsActivityIntegrationEvent>(x.Payload)!)
                .ToArray();

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
        }
    }
}
