using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Security.Agents;
using ToeicSpace.BuildingBlocks.Security.Extensions;
using ToeicSpace.Identity.Application.UnitTests.Support;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Enums;

namespace ToeicSpace.Identity.Application.UnitTests.Security;

/// <summary>Idempotency-Key on agent.act writes (BuildingBlocks.Security, UseAgentIdempotency).</summary>
public sealed class AgentIdempotencyTests
{
    private const string Create = "api/v1/classes/{classId:guid}/assignments";
    private const string Failing = "api/v1/classes/{classId:guid}/posts";
    private const string Slow = "api/v1/class-sessions";

    private static readonly string CreatePath = $"/api/v1/classes/{Guid.NewGuid()}/assignments";
    private static readonly User Teacher = new() { Id = Guid.NewGuid(), Email = "t@example.org", Role = UserRole.Teacher };
    private static readonly User OtherTeacher = new() { Id = Guid.NewGuid(), Email = "o@example.org", Role = UserRole.Teacher };

    [Fact]
    public async Task Repeated_key_replays_the_first_response_without_running_the_write_again()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = ActToken(context, Teacher);

        var first = await host.PostAsync(CreatePath, token, "key-0000001", new { title = "Part 5" });
        var second = await host.PostAsync(CreatePath, token, "key-0000001", new { title = "Part 5" });

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);
        host.Executions.Should().Be(1);
        (await second.Content.ReadAsStringAsync()).Should().Be(await first.Content.ReadAsStringAsync());
        second.Headers.Location.Should().Be(first.Headers.Location);
        second.Headers.GetValues(AgentIdempotencyMiddleware.ReplayedHeader).Should().ContainSingle("true");
        first.Headers.Contains(AgentIdempotencyMiddleware.ReplayedHeader).Should().BeFalse();
    }

    [Fact]
    public async Task Different_keys_and_requests_without_a_key_run_every_time()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = ActToken(context, Teacher);

        await host.PostAsync(CreatePath, token, "key-0000001", new { title = "A" });
        await host.PostAsync(CreatePath, token, "key-0000002", new { title = "A" });
        await host.PostAsync(CreatePath, token, null, new { title = "A" });
        await host.PostAsync(CreatePath, token, null, new { title = "A" });

        host.Executions.Should().Be(4);
    }

    [Fact]
    public async Task Same_key_with_another_body_is_422()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = ActToken(context, Teacher);

        await host.PostAsync(CreatePath, token, "key-0000001", new { title = "A" });
        var reused = await host.PostAsync(CreatePath, token, "key-0000001", new { title = "B" });

        reused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await reused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be(AgentIdempotencyMiddleware.ReusedCode);
        host.Executions.Should().Be(1);
    }

    [Fact]
    public async Task Keys_are_scoped_to_the_teacher()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);

        await host.PostAsync(CreatePath, ActToken(context, Teacher), "key-0000001", new { title = "A" });
        await host.PostAsync(CreatePath, ActToken(context, OtherTeacher), "key-0000001", new { title = "A" });

        host.Executions.Should().Be(2);
    }

    [Fact]
    public async Task The_same_key_on_another_class_is_a_new_request_not_a_replay()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = ActToken(context, Teacher);
        var otherClass = $"/api/v1/classes/{Guid.NewGuid()}/assignments";

        var first = await host.PostAsync(CreatePath, token, "key-0000001", new { title = "A" });
        var other = await host.PostAsync(otherClass, token, "key-0000001", new { title = "A" });
        var again = await host.PostAsync(CreatePath.ToUpperInvariant().Replace("/API/V1/CLASSES/", "/api/v1/classes/") + "/",
            token, "key-0000001", new { title = "A" });

        host.Executions.Should().Be(2);
        other.Headers.Contains(AgentIdempotencyMiddleware.ReplayedHeader).Should().BeFalse();
        (await other.Content.ReadAsStringAsync()).Should().NotBe(await first.Content.ReadAsStringAsync());
        again.Headers.GetValues(AgentIdempotencyMiddleware.ReplayedHeader).Should().ContainSingle("true");
    }

    [Fact]
    public async Task Ordinary_teacher_tokens_are_not_deduplicated()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = context.AccessTokenIssuer.Issue(Teacher, DateTimeOffset.UtcNow).Token;

        await host.PostAsync(CreatePath, token, "key-0000001", new { title = "A" });
        await host.PostAsync(CreatePath, token, "key-0000001", new { title = "A" });

        host.Executions.Should().Be(2);
    }

    [Fact]
    public async Task Failed_writes_are_not_remembered()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = ActToken(context, Teacher);
        var path = $"/api/v1/classes/{Guid.NewGuid()}/posts";

        (await host.PostAsync(path, token, "key-0000001", new { })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await host.PostAsync(path, token, "key-0000001", new { })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        host.Executions.Should().Be(2);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("has space in it")]
    [InlineData("ключ-123456")]
    public async Task Malformed_keys_are_400(string key)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);

        var response = await host.PostAsync(CreatePath, ActToken(context, Teacher), key, new { title = "A" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        host.Executions.Should().Be(0);
    }

    [Fact]
    public async Task A_repeat_while_the_first_call_is_running_is_409()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await Host.StartAsync(context);
        var token = ActToken(context, Teacher);

        var first = host.PostAsync("/api/v1/class-sessions", token, "key-0000009", new { });
        await host.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = await host.PostAsync("/api/v1/class-sessions", token, "key-0000009", new { });
        host.Release.SetResult();

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be(AgentIdempotencyMiddleware.InProgressCode);
        (await first).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static string ActToken(IdentityTestContext context, User teacher)
        => context.AccessTokenIssuer.IssueForTeacherDelegate(
            teacher.Id, IdentityApiHost.AgentSubject, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5)).Token;

    private sealed class Host : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly HttpClient _client;
        private int _executions;

        private Host(WebApplication app)
        {
            _app = app;
            _client = app.GetTestClient();
        }

        public int Executions => _executions;

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public static async Task<Host> StartAsync(IdentityTestContext context)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = context.Issuer,
                ["Jwt:Audience"] = context.Audience,
                ["Jwt:PublicKey"] = context.PublicKey,
                ["AgentAccess:ActAllowlist:0"] = $"POST {Create}",
                ["AgentAccess:ActAllowlist:1"] = $"POST {Failing}",
                ["AgentAccess:ActAllowlist:2"] = $"POST {Slow}"
            });
            builder.Services.AddToeicSpaceJwtAuthentication(builder.Configuration);
            builder.Services.AddAuthorization();

            var app = builder.Build();
            Host? host = null;
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseAgentIdempotency();

            app.MapPost(Create, (HttpContext http) =>
            {
                var n = Interlocked.Increment(ref host!._executions);
                return Results.Created($"/api/v1/assignments/{n}-{Guid.NewGuid()}", new { id = Guid.NewGuid(), n });
            }).RequireAuthorization();
            app.MapPost(Failing, () =>
            {
                Interlocked.Increment(ref host!._executions);
                return Results.Conflict();
            }).RequireAuthorization();
            app.MapPost(Slow, async () =>
            {
                host!.Started.TrySetResult();
                await host.Release.Task;
                return Results.Ok();
            }).RequireAuthorization();

            await app.StartAsync();
            host = new Host(app);
            return host;
        }

        public Task<HttpResponseMessage> PostAsync(string path, string token, string? key, object body)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (key is not null)
            {
                request.Headers.TryAddWithoutValidation(AgentIdempotencyMiddleware.HeaderName, key);
            }

            return _client.SendAsync(request);
        }

        public async ValueTask DisposeAsync()
        {
            Release.TrySetResult();
            _client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
