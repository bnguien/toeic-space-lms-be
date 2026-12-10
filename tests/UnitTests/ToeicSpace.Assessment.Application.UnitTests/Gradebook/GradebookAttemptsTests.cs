using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Assessment.API.Security;
using ToeicSpace.Assessment.Application.DTOs.Gradebook;
using ToeicSpace.Assessment.Application.Features.Gradebook.Queries.GetGradebookAttempts;
using ToeicSpace.Assessment.Domain.Entities;
using ToeicSpace.Assessment.Domain.Enums;
using ToeicSpace.Assessment.Infrastructure.Persistence;
using Xunit;

namespace ToeicSpace.Assessment.Application.UnitTests.Gradebook;

public sealed class InternalApiKeyTests
{
    private const string Key = "0ad12edef024d35e9456546e82e1fcfeac16c11f69a34072f446e8d6f96f8c7c";

    [Fact]
    public void Only_the_exact_key_matches()
    {
        Assert.True(InternalApiKeyAttribute.Matches(Key, Key));
        Assert.False(InternalApiKeyAttribute.Matches(Key, Key + "x"));
        Assert.False(InternalApiKeyAttribute.Matches(Key, Key[..^1]));
        Assert.False(InternalApiKeyAttribute.Matches(Key, string.Empty));
        Assert.False(InternalApiKeyAttribute.Matches(Key, Key.ToUpperInvariant()));
    }

    private static async Task<(IActionResult? Result, bool NextCalled)> ExecuteFilter(
        string? configuredKey, string? suppliedHeader)
    {
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(configuredKey is null
                    ? []
                    : new Dictionary<string, string?> { [InternalApiKeyAttribute.ConfigurationKey] = configuredKey })
                .Build())
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = services };
        if (suppliedHeader is not null)
            httpContext.Request.Headers[InternalApiKeyAttribute.HeaderName] = suppliedHeader;

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var executing = new ActionExecutingContext(actionContext, [], new Dictionary<string, object?>(), new object());
        var nextCalled = false;

        await new InternalApiKeyAttribute().OnActionExecutionAsync(executing, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, [], new object()));
        });

        return (executing.Result, nextCalled);
    }

    [Fact]
    public async Task Filter_returns_503_when_key_is_missing_or_too_short()
    {
        var (missingResult, missingNext) = await ExecuteFilter(null, Key);
        Assert.False(missingNext);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<StatusCodeResult>(missingResult).StatusCode);

        var (shortResult, shortNext) = await ExecuteFilter("short-key", "short-key");
        Assert.False(shortNext);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<StatusCodeResult>(shortResult).StatusCode);
    }

    [Fact]
    public async Task Filter_returns_401_when_header_is_missing_or_wrong()
    {
        var (missingResult, missingNext) = await ExecuteFilter(Key, null);
        Assert.False(missingNext);
        Assert.IsType<UnauthorizedResult>(missingResult);

        var (wrongResult, wrongNext) = await ExecuteFilter(Key, "wrong-key");
        Assert.False(wrongNext);
        Assert.IsType<UnauthorizedResult>(wrongResult);
    }

    [Fact]
    public async Task Filter_invokes_next_when_header_matches()
    {
        var (result, nextCalled) = await ExecuteFilter(Key, Key);
        Assert.True(nextCalled);
        Assert.Null(result);
    }
}

public sealed class GetGradebookAttemptsTests
{
    private static readonly Guid Alice = Guid.NewGuid();
    private static readonly Guid Bob = Guid.NewGuid();
    private static readonly Guid Test1 = Guid.NewGuid();
    private static readonly Guid Set1 = Guid.NewGuid();

    private static ToeicAttempt Attempt(Guid user, Guid? test, Guid? set, AttemptStatus status, DateTime start, int score = 500) =>
        new()
        {
            UserId = user, TestId = test, PracticeSetId = set, Status = status, StartTime = start,
            EndTime = start.AddMinutes(30), TotalScore = score, Mode = test is null ? AttemptMode.Practice : AttemptMode.FullTest,
            Title = "t", TotalCorrect = 7, TotalQuestions = 10
        };

    private static async Task<IReadOnlyList<GradebookAttemptDto>> Run(
        GetGradebookAttemptsQuery query, params ToeicAttempt[] attempts)
    {
        await using var db = new AssessmentDbContext(new DbContextOptionsBuilder<AssessmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.ToeicAttempts.AddRange(attempts);
        await db.SaveChangesAsync();
        return await new GetGradebookAttemptsHandler(db).Handle(query, default);
    }

    private static readonly DateTime Day = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Returns_only_completed_attempts_of_requested_users_and_sources()
    {
        var result = await Run(
            new([Alice], [new(GradebookSourceKind.Test, Test1), new(GradebookSourceKind.PracticeSet, Set1)], null, null),
            Attempt(Alice, Test1, null, AttemptStatus.Completed, Day),
            Attempt(Alice, null, Set1, AttemptStatus.Completed, Day.AddDays(1)),
            Attempt(Alice, Test1, null, AttemptStatus.InProgress, Day),
            Attempt(Alice, Test1, null, AttemptStatus.Abandoned, Day),
            Attempt(Bob, Test1, null, AttemptStatus.Completed, Day),
            Attempt(Alice, Guid.NewGuid(), null, AttemptStatus.Completed, Day));

        Assert.Equal(2, result.Count);
        Assert.All(result, r => Assert.Equal(Alice, r.UserId));
        Assert.Equal(Day, result[0].StartTime);
    }

    [Fact]
    public async Task A_test_id_never_matches_a_practice_set_filter_and_vice_versa()
    {
        var shared = Guid.NewGuid();
        var result = await Run(new([Alice], [new(GradebookSourceKind.PracticeSet, shared)], null, null),
            Attempt(Alice, shared, null, AttemptStatus.Completed, Day));
        Assert.Empty(result);
    }

    [Fact]
    public async Task Time_window_filters_by_start_time()
    {
        var query = new GetGradebookAttemptsQuery([Alice], [new(GradebookSourceKind.Test, Test1)], Day, Day.AddDays(1));
        var result = await Run(query,
            Attempt(Alice, Test1, null, AttemptStatus.Completed, Day.AddDays(-1)),
            Attempt(Alice, Test1, null, AttemptStatus.Completed, Day.AddHours(12)),
            Attempt(Alice, Test1, null, AttemptStatus.Completed, Day.AddDays(2)));
        Assert.Single(result);
    }

    [Fact]
    public void Validator_bounds_users_sources_and_dates()
    {
        var validator = new GetGradebookAttemptsValidator();
        GetGradebookAttemptsQuery Q(Guid[] users, GradebookSourceRef[] sources, DateTime? from = null, DateTime? to = null) =>
            new(users, sources, from, to);
        var one = new GradebookSourceRef(GradebookSourceKind.Test, Test1);

        Assert.True(validator.Validate(Q([Alice], [one])).IsValid);
        Assert.False(validator.Validate(Q([], [one])).IsValid);
        Assert.False(validator.Validate(Q([Alice], [])).IsValid);
        Assert.False(validator.Validate(Q([.. Enumerable.Range(0, GetGradebookAttemptsValidator.MaxUsers + 1).Select(_ => Guid.NewGuid())], [one])).IsValid);
        Assert.False(validator.Validate(Q([Alice], [one], Day.AddDays(1), Day)).IsValid);
    }
}
