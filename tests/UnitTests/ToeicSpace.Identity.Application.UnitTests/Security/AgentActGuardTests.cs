using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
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

/// <summary>
/// The shared validation (BuildingBlocks.Security) every service uses: agent.read stays GET/HEAD only; agent.act may
/// read and perform allowlisted writes, as the teacher, and gets 403 agent_action_not_allowed otherwise.
/// </summary>
public sealed class AgentActGuardTests
{
    private const string Assignments = "api/v1/classes/{classId:guid}/assignments";
    private const string Assignment = "api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}";
    private const string AdminOnly = "api/v1/classes/{classId:guid}/archive";
    private const string Hub = "hubs/classroom";

    private static readonly string ClassPath = $"/api/v1/classes/{Guid.NewGuid()}";

    private static readonly User Teacher = new() { Id = Guid.NewGuid(), Email = "t@example.org", Role = UserRole.Teacher };

    [Fact]
    public async Task Agent_act_write_on_an_allowlisted_endpoint_runs_as_the_teacher_and_is_audited()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        var response = await host.SendAsync(HttpMethod.Post, $"{ClassPath}/assignments", ActToken(context));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be(Teacher.Id.ToString());
        host.Logs.Entries.Should().Contain(entry =>
            entry.Category == AgentAccessGuard.LoggerCategory
            && entry.Level == LogLevel.Information
            && entry.Message.Contains($"POST {Assignments}")
            && entry.Message.Contains(IdentityApiHost.AgentSubject.ToString())
            && entry.Message.Contains(Teacher.Id.ToString()));
    }

    [Fact]
    public async Task Agent_act_write_outside_the_allowlist_is_403_agent_action_not_allowed()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        var response = await host.SendAsync(HttpMethod.Post, $"{ClassPath}/assignments/{Guid.NewGuid()}/attachments", ActToken(context));

        await ShouldBeNotAllowedAsync(response);
        host.Logs.Entries.Should().Contain(entry =>
            entry.Category == AgentAccessGuard.LoggerCategory && entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Agent_act_delete_is_refused_even_when_configured()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        var response = await host.SendAsync(HttpMethod.Delete, $"{ClassPath}/assignments/{Guid.NewGuid()}", ActToken(context));

        await ShouldBeNotAllowedAsync(response);
    }

    [Fact]
    public async Task Agent_act_put_on_an_allowlisted_template_is_allowed_but_another_method_on_it_is_not()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);
        var path = $"{ClassPath}/assignments/{Guid.NewGuid()}";

        (await host.SendAsync(HttpMethod.Put, path, ActToken(context))).StatusCode.Should().Be(HttpStatusCode.OK);
        await ShouldBeNotAllowedAsync(await host.SendAsync(HttpMethod.Patch, path, ActToken(context)));
    }

    [Fact]
    public async Task Agent_act_reads_are_allowed()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        var response = await host.SendAsync(HttpMethod.Get, $"{ClassPath}/assignments", ActToken(context));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Agent_act_cannot_exceed_the_teachers_own_permissions()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        // Allowlisted, but the endpoint itself is Admin only: the normal policy still refuses the teacher.
        var response = await host.SendAsync(HttpMethod.Post, $"{ClassPath}/archive", ActToken(context));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().NotContain(AgentAccessGuard.NotAllowedCode);
    }

    [Fact]
    public async Task Agent_act_cannot_open_a_realtime_hub()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        await ShouldBeNotAllowedAsync(await host.SendAsync(HttpMethod.Get, $"/{Hub}", ActToken(context)));
    }

    [Theory]
    [InlineData("POST", false)]
    [InlineData("PUT", true)]
    [InlineData("DELETE", true)]
    public async Task Agent_read_writes_are_still_rejected(string method, bool item)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);
        var path = item ? $"{ClassPath}/assignments/{Guid.NewGuid()}" : $"{ClassPath}/assignments";

        var response = await host.SendAsync(new HttpMethod(method), path, ReadToken(context));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Agent_read_can_still_read()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);

        (await host.SendAsync(HttpMethod.Get, $"{ClassPath}/assignments", ReadToken(context)))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ordinary_teacher_tokens_are_not_limited_by_the_allowlist()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await GuardHost.StartAsync(context);
        var token = context.AccessTokenIssuer.Issue(Teacher, DateTimeOffset.UtcNow).Token;

        (await host.SendAsync(HttpMethod.Post, $"{ClassPath}/assignments/{Guid.NewGuid()}/attachments", token))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await host.SendAsync(HttpMethod.Delete, $"{ClassPath}/assignments/{Guid.NewGuid()}", token))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public void Allowlist_normalises_entries_and_never_keeps_delete()
    {
        var allowlist = new AgentActAllowlist(
        [
            "post /api/v1/classes/{classId:guid}/posts",
            "DELETE api/v1/classes/{classId:guid}/posts/{postId:guid}",
            "garbage",
            null,
            ""
        ]);

        allowlist.Entries.Should().BeEquivalentTo(["POST api/v1/classes/{classId:guid}/posts"]);
        allowlist.IsAllowed("POST", "api/v1/classes/{classId:guid}/posts").Should().BeTrue();
        allowlist.IsAllowed("PUT", "api/v1/classes/{classId:guid}/posts").Should().BeFalse();
        allowlist.IsAllowed("DELETE", "api/v1/classes/{classId:guid}/posts/{postId:guid}").Should().BeFalse();
        allowlist.IsAllowed("POST", null).Should().BeFalse();
    }

    [Fact]
    public void Allowlist_is_bound_from_AgentAccess_ActAllowlist()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AgentAccess:ActAllowlist:0"] = $"POST {Assignments}",
                ["AgentAccess:ActAllowlist:1"] = $"PUT {Assignment}"
            })
            .Build();

        AgentActAllowlist.FromConfiguration(configuration).Entries.Should().HaveCount(2);
        AgentActAllowlist.FromConfiguration(new ConfigurationBuilder().Build()).Entries.Should().BeEmpty();
    }

    [Fact]
    public void Actor_is_read_from_the_act_object()
    {
        var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim("act", """{"sub":"agent-1"}""")]));

        AgentAccessGuard.ActorOf(principal).Should().Be("agent-1");
    }

    private static string ActToken(IdentityTestContext context)
        => context.AccessTokenIssuer.IssueForTeacherDelegate(
            Teacher.Id, IdentityApiHost.AgentSubject, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5)).Token;

    private static string ReadToken(IdentityTestContext context)
        => context.AccessTokenIssuer.IssueForAgent(
            IdentityApiHost.AgentSubject, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(10), "admin:1").Token;

    private static async Task ShouldBeNotAllowedAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("status").GetInt32().Should().Be(403);
        problem.GetProperty("code").GetString().Should().Be(AgentAccessGuard.NotAllowedCode);
    }

    private sealed class TestHub : Microsoft.AspNetCore.SignalR.Hub;

    /// <summary>A service with the shared JWT validation, teacher-style policies and a few class endpoints.</summary>
    private sealed class GuardHost : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly HttpClient _client;

        private GuardHost(WebApplication app, CapturingLoggerProvider logs)
        {
            _app = app;
            _client = app.GetTestClient();
            Logs = logs;
        }

        public CapturingLoggerProvider Logs { get; }

        public static async Task<GuardHost> StartAsync(IdentityTestContext context)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = context.Issuer,
                ["Jwt:Audience"] = context.Audience,
                ["Jwt:PublicKey"] = context.PublicKey,
                ["AgentAccess:ActAllowlist:0"] = $"POST {Assignments}",
                ["AgentAccess:ActAllowlist:1"] = $"PUT {Assignment}",
                ["AgentAccess:ActAllowlist:2"] = $"DELETE {Assignment}",
                ["AgentAccess:ActAllowlist:3"] = $"POST {AdminOnly}"
            });
            var logs = new CapturingLoggerProvider();
            builder.Logging.ClearProviders();
            builder.Logging.AddProvider(logs);
            builder.Services.AddToeicSpaceJwtAuthentication(builder.Configuration);
            builder.Services.AddAuthorizationBuilder()
                .AddPolicy("staff", policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
                .AddPolicy("admin", policy => policy.RequireAuthenticatedUser().RequireRole("Admin"));

            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();

            static IResult Subject(HttpContext http) => Results.Text(http.User.FindFirst("sub")?.Value ?? "");
            app.MapGet(Assignments, Subject).RequireAuthorization("staff");
            app.MapPost(Assignments, Subject).RequireAuthorization("staff");
            app.MapPut(Assignment, Subject).RequireAuthorization("staff");
            app.MapPatch(Assignment, Subject).RequireAuthorization("staff");
            app.MapDelete(Assignment, Subject).RequireAuthorization("staff");
            app.MapPost($"{Assignment}/attachments", Subject).RequireAuthorization("staff");
            app.MapPost(AdminOnly, Subject).RequireAuthorization("admin");
            app.MapGet(Hub, Subject).RequireAuthorization("staff").WithMetadata(new HubMetadata(typeof(TestHub)));
            await app.StartAsync();
            return new GuardHost(app, logs);
        }

        public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
        {
            var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return _client.SendAsync(request);
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
