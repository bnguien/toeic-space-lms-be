using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.BuildingBlocks.Security.Agents;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Security;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

/// <summary>
/// The teacher assistant's write allowlist (W1–W14; W15 lives in Assessment) (AgentAccess:ActAllowlist in Classroom's appsettings.json) names real
/// Classroom endpoints exactly as the shared JWT validation sees them (method + route template), every one of them is
/// open to the Teacher role, and none is a DELETE.
/// </summary>
public sealed class AgentActAllowlistTests
{
    private static readonly string[] Expected =
    [
        "POST api/v1/classes/{classId:guid}/assignments",                                             // W1
        "PUT api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}",                          // W2
        "PATCH api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}/status",                 // W3
        "POST api/v1/classes/{classId:guid}/posts",                                                   // W4
        "PUT api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}/submissions/{studentId:guid}/versions/{submissionId:guid}/grade", // W5
        "PUT api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}/students/{studentId:guid}/feedback", // W6
        "PUT api/v1/class-sessions/{sessionId:guid}/attendance/{studentId:guid}",                     // W7
        "POST api/v1/classes/{classId:guid}/meetings/instant",                                        // W8
        "PUT api/v1/classes/{classId:guid}/gradebook/assignments/{assignmentId:guid}/publication",    // W9
        "POST api/v1/class-sessions",                                                                 // W10
        "POST api/v1/class-sessions/{id:guid}/cancel",                                                // W11
        "POST api/v1/classes/{classId:guid}/materials",                                               // W12
        "POST api/v1/class-sessions/{id:guid}/complete"                                               // W13
    ];

    /// <summary>
    /// W14 send_message (MessagingController, branch feat/teacher-student-messaging). Configured ahead of the merge:
    /// checked against the endpoints as soon as the controller is part of this assembly.
    /// </summary>
    private static readonly string[] Messaging =
    [
        "POST api/v1/messaging/conversations",                                                        // W14 get-or-create
        "POST api/v1/messaging/conversations/{conversationId:guid}/messages"                          // W14 send
    ];

    private static bool MessagingShipped =>
        typeof(ClassAssignmentsController).Assembly.GetType("ToeicSpace.Classroom.API.Controllers.MessagingController") is not null;

    [Fact]
    public void Configured_allowlist_is_W1_to_W14()
    {
        var allowlist = AgentActAllowlist.FromConfiguration(LoadConfiguration());

        Assert.Equal(Expected.Concat(Messaging).OrderBy(x => x), allowlist.Entries.OrderBy(x => x));
        Assert.DoesNotContain(allowlist.Entries, entry => entry.StartsWith("DELETE", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_entry_matches_exactly_one_endpoint_that_a_teacher_may_call()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(ClassAssignmentsController).Assembly);
        AuthorizationPolicies.Register(builder.Services);
        using var app = builder.Build();
        app.MapControllers();

        var policies = app.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method => (Key: $"{method} {endpoint.RoutePattern.RawText}", Endpoint: endpoint)))
            .ToList();
        var allowlist = AgentActAllowlist.FromConfiguration(LoadConfiguration());

        foreach (var entry in MessagingShipped ? Expected.Concat(Messaging) : Expected)
        {
            var matches = endpoints.Where(x => string.Equals(x.Key, entry, StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.True(matches.Count == 1, $"{entry} matched {matches.Count} endpoints");

            var (method, template) = (entry[..entry.IndexOf(' ')], entry[(entry.IndexOf(' ') + 1)..]);
            Assert.True(allowlist.IsAllowed(method, matches[0].Endpoint.RoutePattern.RawText), entry);

            var roles = matches[0].Endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(data => data.Policy)
                .OfType<string>()
                .Select(policy => policies.GetPolicyAsync(policy).GetAwaiter().GetResult()!)
                .SelectMany(policy => policy.Requirements.OfType<Microsoft.AspNetCore.Authorization.Infrastructure.RolesAuthorizationRequirement>())
                .ToList();
            Assert.NotEmpty(roles);
            Assert.All(roles, requirement => Assert.Contains("Teacher", requirement.AllowedRoles));
        }
    }

    private static IConfiguration LoadConfiguration()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ToeicSpace.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(dir.FullName, "src/Services/Classroom/ToeicSpace.Classroom.API/appsettings.json"))
            .Build();
    }
}
