using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using ToeicSpace.Identity.Application.UnitTests.Support;
using ToeicSpace.Identity.Domain.Enums;

namespace ToeicSpace.Identity.Application.UnitTests.Security;

/// <summary>
/// POST api/v1/agent/token: with X-On-Behalf-Role teacher the assistant gets a delegated token for an active teacher
/// (scope agent.act, at most 5 minutes); the admin path keeps issuing the read-only agent.read token.
/// </summary>
public sealed class DelegatedTeacherTokenTests
{
    private const string TokenPath = "/api/v1/agent/token";

    [Fact]
    public async Task Teacher_delegation_issues_an_agent_act_token_for_that_teacher()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var teacher = await context.AddUserAsync("teacher@example.org", UserRole.Teacher);
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(teacher.Id.ToString(), "teacher"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());

        token.Alg.Should().Be("ES256");
        token.Typ.Should().Be("at+jwt");
        token.GetClaim("sub").Value.Should().Be(teacher.Id.ToString());
        token.GetClaim("role").Value.Should().Be("Teacher");
        token.GetClaim("scope").Value.Should().Be("agent.act");
        token.GetPayloadValue<JsonElement>("act").GetProperty("sub").GetString()
            .Should().Be(IdentityApiHost.AgentSubject.ToString());
        (token.ValidTo - token.IssuedAt).Should().BeLessThanOrEqualTo(TimeSpan.FromMinutes(5));
        host.Logs.Entries.Should().Contain(entry => entry.Message.Contains("Delegated assistant token issued"));
    }

    [Theory]
    [InlineData(UserRole.User, UserStatus.Active, true)]
    [InlineData(UserRole.Admin, UserStatus.Active, true)]
    [InlineData(UserRole.Teacher, UserStatus.Suspended, true)]
    [InlineData(UserRole.Teacher, UserStatus.Inactive, true)]
    [InlineData(UserRole.Teacher, UserStatus.PendingActivation, true)]
    [InlineData(UserRole.Teacher, UserStatus.Active, false)]
    public async Task Non_teacher_inactive_or_unverified_accounts_are_refused(UserRole role, UserStatus status, bool verified)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var user = await context.AddUserAsync("someone@example.org", role, status, verified);
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(user.Id.ToString(), "teacher"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("accessToken");
    }

    [Fact]
    public async Task Unknown_user_is_refused()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(Guid.NewGuid().ToString(), "teacher"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData(null)]
    public async Task Teacher_delegation_requires_a_user_id(string? onBehalfOf)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(onBehalfOf, "teacher"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Wrong_key_is_rejected_before_the_teacher_is_looked_up()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var teacher = await context.AddUserAsync("teacher@example.org", UserRole.Teacher);
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(teacher.Id.ToString(), "teacher", key: "wrong"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("admin:42", "admin")]
    [InlineData("admin:42", null)]
    public async Task Admin_path_still_issues_the_read_only_token(string onBehalfOf, string? role)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(onBehalfOf, role));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        token.GetClaim("sub").Value.Should().Be(IdentityApiHost.AgentSubject.ToString());
        token.GetClaim("role").Value.Should().Be("Admin");
        token.GetClaim("scope").Value.Should().Be("agent.read");
        token.GetClaim("act").Value.Should().Be("admin:42");
        (token.ValidTo - token.IssuedAt).Should().Be(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public async Task Without_on_behalf_headers_the_token_is_unchanged()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        await using var host = await IdentityApiHost.StartAsync(context);

        var response = await host.Client.SendAsync(TokenRequest(null, null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        token.GetClaim("scope").Value.Should().Be("agent.read");
        token.TryGetClaim("act", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Issuer_caps_delegated_tokens_at_five_minutes()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var issuedAt = DateTimeOffset.UtcNow;

        var issued = context.AccessTokenIssuer.IssueForTeacherDelegate(
            Guid.NewGuid(), IdentityApiHost.AgentSubject, issuedAt, TimeSpan.FromHours(1));

        (issued.ExpiresAt - issuedAt).Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task One_assistant_host_can_mint_tokens_for_many_teachers_a_minute()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var teachers = new List<string>();
        for (var i = 0; i < 25; i++)
        {
            teachers.Add((await context.AddUserAsync($"teacher{i}@example.org", UserRole.Teacher)).Id.ToString());
        }

        await using var host = await IdentityApiHost.StartAsync(context);

        foreach (var teacher in teachers)
        {
            (await host.Client.SendAsync(TokenRequest(teacher, "teacher"))).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    private static HttpRequestMessage TokenRequest(string? onBehalfOf, string? role, string key = IdentityApiHost.AgentKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, TokenPath);
        request.Headers.Add("X-Agent-Key", key);
        if (onBehalfOf is not null)
        {
            request.Headers.Add("X-On-Behalf-Of", onBehalfOf);
        }

        if (role is not null)
        {
            request.Headers.Add("X-On-Behalf-Role", role);
        }

        return request;
    }
}
