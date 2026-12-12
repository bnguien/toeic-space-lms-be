using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Services.Assessment;
using ToeicSpace.Classroom.Infrastructure.Services.Gradebook;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class AssessmentResilienceTests
{
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 3)]
    public async Task Catalog_reads_recover_or_exhaust_the_retry_budget(bool recover, int expectedCalls)
    {
        var id = Guid.NewGuid();
        var transport = new Transport((call, _, _) => Task.FromResult(recover && call == 2
            ? Response(HttpStatusCode.OK, $$"""{"id":"{{id}}","title":"Practice","questionCount":10,"durationMinutes":5}""")
            : Response(HttpStatusCode.ServiceUnavailable)));
        using var http = Client(transport);
        var lookup = () => Catalog(http).GetPublishedSourceAsync(AssignmentKind.Test, id, default);

        if (recover)
            Assert.Equal(id, (await lookup().WaitAsync(TimeSpan.FromSeconds(5)))!.Id);
        else
            Assert.Equal(503, (await Assert.ThrowsAsync<ClassRuleException>(
                () => lookup().WaitAsync(TimeSpan.FromSeconds(5)))).StatusCode);
        Assert.Equal(expectedCalls, transport.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Catalog_never_retries_nontransient_responses(HttpStatusCode status)
    {
        var transport = new Transport((_, _, _) => Task.FromResult(Response(status)));
        using var http = Client(transport);
        var lookup = () => Catalog(http).GetPublishedSourceAsync(AssignmentKind.Test, Guid.NewGuid(), default);

        if (status == HttpStatusCode.NotFound) Assert.Null(await lookup());
        else Assert.Equal("assessment_unavailable", (await Assert.ThrowsAsync<ClassRuleException>(lookup)).Code);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task Mutating_draw_is_sent_once_even_if_the_response_is_lost()
    {
        var transport = new Transport((_, request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.EndsWith("/draws", request.RequestUri!.AbsolutePath);
            throw new HttpRequestException("Response lost after write.");
        });
        using var http = Client(transport);
        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Catalog(http).DrawPracticeSetAsync("Practice", new PracticeDrawInput(5, null, 10), [], default));

        Assert.Equal(503, error.StatusCode);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task Circuit_opens_after_three_failures_and_allows_one_probe_before_recovering()
    {
        var clock = new ManualClock();
        var probeEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseProbe = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new Transport(async (call, _, ct) =>
        {
            if (call < 4) return Response(HttpStatusCode.ServiceUnavailable);
            if (call == 4)
            {
                probeEntered.SetResult();
                await releaseProbe.Task.WaitAsync(ct);
            }
            return Response(HttpStatusCode.OK, "[]");
        });
        using var http = Client(transport, clock);
        var attempts = () => Results(http).GetAttemptsAsync([Guid.NewGuid()], [new(AssignmentKind.Test, Guid.NewGuid(), Guid.NewGuid())], default);
        for (var i = 0; i < 4; i++)
            await Assert.ThrowsAsync<ClassRuleException>(attempts);
        Assert.Equal(3, transport.Calls);

        clock.Now += TimeSpan.FromSeconds(15);
        var probe = attempts();
        await probeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await Assert.ThrowsAsync<ClassRuleException>(attempts);
            Assert.Equal(4, transport.Calls);
        }
        finally
        {
            releaseProbe.SetResult();
        }
        Assert.Empty(await probe);
        Assert.Empty(await attempts());
        Assert.Equal(5, transport.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Caller_cancellation_is_propagated_and_http_timeout_is_mapped(bool callerCancels)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new Transport(async (_, _, ct) =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            throw new InvalidOperationException();
        });
        using var http = Client(transport);
        http.Timeout = callerCancels ? TimeSpan.FromSeconds(5) : TimeSpan.FromMilliseconds(100);
        using var caller = new CancellationTokenSource();
        var attempts = Results(http).GetAttemptsAsync([Guid.NewGuid()], [new(AssignmentKind.Test, Guid.NewGuid(), Guid.NewGuid())], caller.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (callerCancels)
        {
            await caller.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => attempts.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        else
        {
            Assert.Equal(503, (await Assert.ThrowsAsync<ClassRuleException>(
                () => attempts.WaitAsync(TimeSpan.FromSeconds(5)))).StatusCode);
        }
        Assert.Equal(1, transport.Calls);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[{}]")]
    [InlineData("not json")]
    public async Task Malformed_gradebook_payload_is_not_an_empty_success(string payload)
    {
        var transport = new Transport((_, request, _) =>
        {
            Assert.Equal("test-key", Assert.Single(request.Headers.GetValues(AssessmentResultsClient.HeaderName)));
            return Task.FromResult(Response(HttpStatusCode.OK, payload));
        });
        using var http = Client(transport);
        var failure = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Results(http).GetAttemptsAsync([Guid.NewGuid()], [new(AssignmentKind.Test, Guid.NewGuid(), Guid.NewGuid())], default));

        Assert.Equal("assessment_unavailable", failure.Code);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task Gradebook_does_not_default_missing_scores_to_zero()
    {
        var user = Guid.NewGuid();
        var source = Guid.NewGuid();
        var payload = $$"""
            [{"attemptId":"{{Guid.NewGuid()}}","userId":"{{user}}","testId":"{{source}}",
              "mode":"FullTest","title":"Test","startTime":"2026-11-01T00:00:00Z",
              "durationSeconds":10,"listeningScore":100,"readingScore":100,"totalCorrect":20,"totalQuestions":50}]
            """;
        using var http = Client(new Transport((_, _, _) => Task.FromResult(Response(HttpStatusCode.OK, payload))));

        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Results(http).GetAttemptsAsync([user], [new(AssignmentKind.Test, source, Guid.NewGuid())], default));

        Assert.Equal("assessment_unavailable", error.Code);
    }

    [Fact]
    public async Task Gradebook_does_not_return_partial_batches_when_a_later_batch_fails()
    {
        var transport = new Transport((call, _, _) => Task.FromResult(call == 1
            ? Response(HttpStatusCode.OK, "[]")
            : Response(HttpStatusCode.ServiceUnavailable)));
        using var http = Client(transport);
        var users = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()).ToArray();

        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Results(http).GetAttemptsAsync(users, [new(AssignmentKind.Test, Guid.NewGuid(), Guid.NewGuid())], default));

        Assert.Equal("assessment_unavailable", error.Code);
        Assert.Equal(2, transport.Calls);
    }

    [Fact]
    public async Task Catalog_payload_for_another_id_is_not_not_found()
    {
        var response = $$"""{"id":"{{Guid.NewGuid()}}","title":"Another resource"}""";
        using var http = Client(new Transport((_, _, _) => Task.FromResult(Response(HttpStatusCode.OK, response))));
        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Catalog(http).GetPublishedSourceAsync(AssignmentKind.Test, Guid.NewGuid(), default));
        Assert.Equal(503, error.StatusCode);
    }

    private static HttpResponseMessage Response(HttpStatusCode status, string payload = "")
        => new(status) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };

    private static HttpClient Client(HttpMessageHandler transport, TimeProvider? clock = null)
        => new(new AssessmentResilienceHandler(clock ?? TimeProvider.System) { InnerHandler = transport })
            { Timeout = TimeSpan.FromSeconds(10) };

    private static AssessmentCatalogClient Catalog(HttpClient client)
        => new(client, Options.Create(new AssessmentOptions { BaseUrl = "http://assessment-api:8080" }),
            new HttpContextAccessor(), NullLogger<AssessmentCatalogClient>.Instance);

    private static AssessmentResultsClient Results(HttpClient client)
        => new(client, new AssessmentResultsOptions { BaseUrl = "http://assessment-api:8080", InternalApiKey = "test-key" },
            NullLogger<AssessmentResultsClient>.Instance);

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Transport(Func<int, HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        private int calls;
        public int Calls => Volatile.Read(ref calls);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => respond(Interlocked.Increment(ref calls), request, cancellationToken);
    }
}
