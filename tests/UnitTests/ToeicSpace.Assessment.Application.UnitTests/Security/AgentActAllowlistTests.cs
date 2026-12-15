using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Assessment.API.Controllers;
using ToeicSpace.Assessment.API.Security;
using ToeicSpace.BuildingBlocks.Security.Agents;

namespace ToeicSpace.Assessment.Application.UnitTests.Security;

/// <summary>
/// Assessment's part of the teacher assistant allowlist names real endpoints, open to teachers, and contains no
/// DELETE: W15 create practice set, plus the two calls Classroom makes downstream with the teacher's (delegated)
/// token while serving W1 and the practice-pool read (pool: read-only POST; draws: the set a practice assignment uses).
/// </summary>
public sealed class AgentActAllowlistTests
{
    private const string W15 = "POST api/v1/practice-sets";
    private const string W1Pool = "POST api/v1/practice-sets/pool";
    private const string W1Draw = "POST api/v1/practice-sets/draws";

    [Fact]
    public void Configured_allowlist_is_W15_and_the_W1_downstream_calls()
    {
        AgentActAllowlist.FromConfiguration(LoadConfiguration()).Entries.Should().BeEquivalentTo([W15, W1Pool, W1Draw]);
    }

    [Theory]
    [InlineData(W15)]
    [InlineData(W1Pool)]
    [InlineData(W1Draw)]
    public void Entry_matches_exactly_one_endpoint_open_to_teachers(string entry)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(PracticeSetsController).Assembly);
        using var app = builder.Build();
        app.MapControllers();

        var matches = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                .Any(method => string.Equals($"{method} {endpoint.RoutePattern.RawText}", entry, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        matches.Should().ContainSingle();
        AgentActAllowlist.FromConfiguration(LoadConfiguration())
            .IsAllowed("POST", matches[0].RoutePattern.RawText).Should().BeTrue();
        matches[0].Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
            .Should().Contain(AuthorizationPolicies.ContentManager);
        AuthorizationPolicies.ContentManagerRoles.Should().Contain("Teacher");
    }

    private static IConfiguration LoadConfiguration()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ToeicSpace.slnx"))) dir = dir.Parent;
        dir.Should().NotBeNull();
        return new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(dir!.FullName, "src/Services/Assessment/ToeicSpace.Assessment.API/appsettings.json"))
            .Build();
    }
}
