using ToeicSpace.Assessment.Application.Features.PracticeSets.Commands.DrawPracticeSet;
using ToeicSpace.Assessment.Application.Features.PracticeSets.Commands.UpdatePracticeSetStatus;
using ToeicSpace.Assessment.Application.Features.PracticeSets.Queries.GetPracticePool;
using ToeicSpace.Assessment.Application.Features.PracticeSets.Queries.GetPracticeSets;
using ToeicSpace.Assessment.Application.Services;

namespace ToeicSpace.Assessment.Application.UnitTests.PracticeSets;

public class PracticeSetDrawTests
{
    private readonly TestDatabase db = new();
    private readonly FakeCurrentUser teacher = FakeCurrentUser.ContentManager();
    private readonly List<Guid> levelTwo = [];
    private readonly List<Guid> levelThree = [];

    public PracticeSetDrawTests()
    {
        // Ten Part 5 questions: 1-6 in the Level 2 set, 5-10 in the Level 3 set.
        var questions = Enumerable.Range(1, 10).Select(n => db.AddQuestion(null, ToeicPart.Part5, null, questionText: $"Q{n}").Id).ToList();
        levelTwo.AddRange(questions.Take(6));
        levelThree.AddRange(questions.Skip(4));
        db.AddPracticeSetItems(db.AddPracticeSet(ToeicPart.Part5, kind: PracticeSetKind.Level, level: 2).Id, [.. levelTwo]);
        db.AddPracticeSetItems(db.AddPracticeSet(ToeicPart.Part5, kind: PracticeSetKind.Level, level: 3).Id, [.. levelThree]);
    }

    private DrawPracticeSetHandler Draw() =>
        new(db.Context, new PracticePool(db.Context), teacher, TestDatabase.Logger<DrawPracticeSetHandler>());

    private GetPracticePoolHandler Pool() => new(new PracticePool(db.Context), teacher);

    [Fact]
    public async Task Draw_takes_random_questions_of_the_chosen_levels_into_a_hidden_read_only_set()
    {
        var drawn = await Draw().Handle(new("Lớp A · Part 5", ToeicPart.Part5, 5, [2]), default);

        drawn.Kind.Should().Be(PracticeSetKind.Assignment);
        drawn.Status.Should().Be(ContentStatus.Active);
        drawn.Items.Should().HaveCount(5);
        drawn.Items.Select(item => item.QuestionId).Should().OnlyContain(id => levelTwo.Contains(id));

        var catalog = await new GetPracticeSetsHandler(db.Context, teacher).Handle(new(), default);
        catalog.Items.Should().NotContain(item => item.Id == drawn.Id);

        var edit = () => new UpdatePracticeSetStatusHandler(db.Context, FakeCurrentUser.Admin(), db.CacheInvalidator)
            .Handle(new(drawn.Id, ContentStatus.Archived), default);
        (await edit.Should().ThrowAsync<AppException>()).Which.Code.Should().Be(ErrorCodes.PracticeSetReadOnly);
    }

    [Fact]
    public async Task Questions_the_class_already_got_are_never_drawn_again()
    {
        var first = await Draw().Handle(new("Tuần 1", ToeicPart.Part5, 5, [2, 3]), default);

        var pool = await Pool().Handle(new(ToeicPart.Part5, [2], [first.Id]), default);
        var left = 10 - 5;
        pool.Available.Should().Be(levelTwo.Count(id => first.Items.All(item => item.QuestionId != id)));
        pool.Levels.Select(level => level.Level).Should().Equal(2, 3);

        var second = await Draw().Handle(new("Tuần 2", ToeicPart.Part5, left, [], [first.Id]), default);
        second.Items.Select(item => item.QuestionId)
            .Should().NotIntersectWith(first.Items.Select(item => item.QuestionId));

        var none = () => Draw().Handle(new("Tuần 3", ToeicPart.Part5, 5, [], [first.Id, second.Id]), default);
        (await none.Should().ThrowAsync<AppException>()).Which.Code.Should().Be(ErrorCodes.PracticePoolShort);
    }

    [Fact]
    public async Task A_passage_group_is_drawn_and_excluded_as_a_whole()
    {
        var groups = new[] { 4, 3, 2 }.Select(size =>
        {
            var passage = db.AddPassage(null, ToeicPart.Part6, "Memo");
            return Enumerable.Range(1, size)
                .Select(n => db.AddQuestion(null, ToeicPart.Part6, null, passage.Id, questionText: $"Q{n}").Id)
                .ToList();
        }).ToList();

        var drawn = await Draw().Handle(new("Part 6", ToeicPart.Part6, 5, []), default);
        var ids = drawn.Items.Select(item => item.QuestionId).ToList();
        groups.Should().OnlyContain(group => group.All(ids.Contains) || !group.Any(ids.Contains));
        ids.Count.Should().BeGreaterThanOrEqualTo(5);

        var pool = await Pool().Handle(new(ToeicPart.Part6, [], [drawn.Id]), default);
        pool.Available.Should().Be(9 - ids.Count);
    }
}
