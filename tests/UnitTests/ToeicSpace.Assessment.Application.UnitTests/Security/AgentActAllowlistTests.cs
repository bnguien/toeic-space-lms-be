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
/// Assessment's part of the teacher assistant allowlist (W15 create practice set) names a real endpoint, open to
/// teachers, and contains no DELETE.
/// </summary>
public sealed class AgentActAllowlistTests
{
    private const string W15 = "POST api/v1/practice-sets";

    [Fact]
    public void Configured_allowlist_is_W15_only()
    {
        AgentActAllowlist.FromConfiguration(LoadConfiguration()).Entries.Should().BeEquivalentTo([W15]);
    }

    [Fact]
    public void W15_matches_exactly_one_endpoint_open_to_teachers()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(PracticeSetsController).Assembly);
        using var app = builder.Build();
        app.MapControllers();

        var matches = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                .Any(method => string.Equals($"{method} {endpoint.RoutePattern.RawText}", W15, StringComparison.OrdinalIgnoreCase)))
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
