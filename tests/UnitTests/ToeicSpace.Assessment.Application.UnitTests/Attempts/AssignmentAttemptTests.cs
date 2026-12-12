using ToeicSpace.Assessment.Application.Features.Attempts.Commands.DiscardAttempt;
using ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetAssignmentAttemptUsage;
using ToeicSpace.Assessment.Application.Models.Attempts;

namespace ToeicSpace.Assessment.Application.UnitTests.Attempts;

public sealed class AssignmentAttemptTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Shortened_closing_time_blocks_further_work_without_affecting_independent_attempts(bool fullTest)
    {
        using var h = new AttemptTestHarness();
        var source = fullTest ? h.AddPublishedTest().Id : PracticeSelectionTests.AddPart5Set(h, 5).Id;
        var scope = new AssignmentAttemptContext(Guid.NewGuid(), h.User.UserId!.Value, 2);
        var active = fullTest ? await h.StartTest(source, AttemptMode.FullTest, assignment: scope)
            : await h.StartSet(source, assignment: scope);
        await h.Save(active.Id, active.Questions[0].Id, AnswerOption.B);
        h.AssignmentPolicy.CloseAt = h.Now;
        var write = await Assert.ThrowsAsync<AppException>(() => h.Save(active.Id, active.Questions[1].Id, AnswerOption.C));
        Assert.Equal("assignment_closed", write.Code);
        Assert.Equal("assignment_closed", (await Assert.ThrowsAsync<AppException>(() => h.Submit(active.Id))).Code);
        var retry = await Assert.ThrowsAsync<AppException>(() => fullTest
            ? h.StartTest(source, AttemptMode.FullTest, assignment: scope) : h.StartSet(source, assignment: scope));
        Assert.Equal("assignment_closed", retry.Code);

        var independent = fullTest ? await h.StartTest(source, AttemptMode.FullTest) : await h.StartSet(source);
        Assert.Null(independent.AssignmentId);
        await h.Save(independent.Id, independent.Questions[0].Id, AnswerOption.B);
        h.AssignmentPolicy.CloseAt = h.Now.AddMinutes(1);
        Assert.Equal(active.Id, (fullTest ? await h.StartTest(source, AttemptMode.FullTest, assignment: scope)
            : await h.StartSet(source, assignment: scope)).Id);
    }

    [Fact]
    public async Task Timed_cleanup_uses_assignment_close_instead_of_worker_run_time()
    {
        using var h = new AttemptTestHarness();
        var source = h.AddPublishedTest();
        var scope = new AssignmentAttemptContext(Guid.NewGuid(), h.User.UserId!.Value, 1);
        var attempt = await h.StartTest(source.Id, AttemptMode.FullTest, assignment: scope);
        await h.Save(attempt.Id, attempt.Questions[0].Id, AnswerOption.B);
        var close = h.Now.AddMinutes(10);
        h.AssignmentPolicy.CloseAt = close;
        h.Advance(TimeSpan.FromHours(3));
        await h.Cleanup();
        var persisted = h.Db.Context.ToeicAttempts.Single(x => x.Id == attempt.Id);
        Assert.Equal(close, persisted.EndTime);
        Assert.Equal(AttemptStatus.Completed, persisted.Status);
        Assert.Equal(scope.AssignmentId, persisted.AssignmentId);
    }

    [Fact]
    public async Task Full_tests_resume_and_submit_in_their_original_assignment()
    {
        using var h = new AttemptTestHarness();
        var test = h.AddPublishedTest();
        var scope = new AssignmentAttemptContext(Guid.NewGuid(), h.User.UserId!.Value, 1);
        var original = await h.StartTest(test.Id, AttemptMode.FullTest, assignment: scope);
        var secondAssignment = await h.StartTest(test.Id, AttemptMode.FullTest,
            assignment: scope with { AssignmentId = Guid.NewGuid() });
        var practice = await h.StartTest(test.Id, AttemptMode.FullTest);
        Assert.Null(practice.AssignmentId);
        Assert.NotEqual(original.Id, secondAssignment.Id);
        Assert.NotEqual(original.Id, practice.Id);
        Assert.Equal(original.Id, (await h.StartTest(test.Id, AttemptMode.FullTest, assignment: scope)).Id);

        var usage = await new GetAssignmentAttemptUsageHandler(h.Db.Context, h.Access)
            .Handle(new(scope.AssignmentId, scope.StudentId), default);
        Assert.Equal(1, usage.UsedAttempts);
        Assert.Equal(original.Id, usage.ActiveAttemptId);

        await h.Submit(original.Id);
        Assert.Equal(scope.AssignmentId, (await h.Review(original.Id)).AssignmentId);
        var exhausted = await Assert.ThrowsAsync<AppException>(() =>
            h.StartTest(test.Id, AttemptMode.FullTest, assignment: scope));
        Assert.Equal("assignment_attempt_limit_reached", exhausted.Code);

        var retake = await Assert.ThrowsAsync<AppException>(() => h.Retake(original.Id, RetakeScope.All));
        Assert.Equal("assignment_retake_requires_launch", retake.Code);
        var wrongSource = h.AddPublishedTest();
        var mismatch = await Assert.ThrowsAsync<AppException>(() =>
            h.StartTest(wrongSource.Id, AttemptMode.FullTest, assignment: scope with { MaxAttempts = null }));
        Assert.Equal("assignment_source_mismatch", mismatch.Code);

        h.User = FakeCurrentUser.Learner();
        await Assert.ThrowsAsync<AppException>(() => h.Review(original.Id));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(null)]
    public async Task Practice_set_keeps_usage_after_discard_and_expiry(int? limit)
    {
        using var h = new AttemptTestHarness();
        var set = h.Db.AddPracticeSet(ToeicPart.Part5, kind: PracticeSetKind.Assignment, title: "Assigned Part 5");
        var question = h.Db.AddQuestion(null, ToeicPart.Part5, null);
        h.Db.AddPracticeSetItems(set.Id, [question.Id]);
        var scope = new AssignmentAttemptContext(Guid.NewGuid(), h.User.UserId!.Value, limit);
        await Assert.ThrowsAsync<AppException>(() => h.StartSet(set.Id));
        var first = await h.StartSet(set.Id, assignment: scope);
        Assert.Equal(scope.AssignmentId, first.AssignmentId);
        await new DiscardAttemptHandler(h.Access).Handle(new(first.Id), default);

        var second = await h.StartSet(set.Id, assignment: scope);
        Assert.NotEqual(first.Id, second.Id);
        h.Advance(TimeSpan.FromDays(8));
        await h.Cleanup();

        var usage = await new GetAssignmentAttemptUsageHandler(h.Db.Context, h.Access)
            .Handle(new(scope.AssignmentId, scope.StudentId), default);
        Assert.Equal(2, usage.UsedAttempts);
        Assert.Null(usage.ActiveAttemptId);
        if (limit.HasValue)
        {
            var exhausted = await Assert.ThrowsAsync<AppException>(() => h.StartSet(set.Id, assignment: scope));
            Assert.Equal("assignment_attempt_limit_reached", exhausted.Code);
        }
        else
        {
            var third = await h.StartSet(set.Id, assignment: scope);
            Assert.NotEqual(second.Id, third.Id);
        }
    }
}
