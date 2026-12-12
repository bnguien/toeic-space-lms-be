using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Security;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassPostsRoutingTests
{
    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 0)]
    public void Preview_routes_match_the_gateway_and_are_removed_outside_preview(bool preview, int expected)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddControllers(options =>
        {
            if (!preview) options.Conventions.Add(new PostPreviewConvention());
        }).AddApplicationPart(typeof(ClassPostsController).Assembly);
        using var provider = services.BuildServiceProvider();
        var routes = provider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .Where(x => x.RouteValues["controller"] == "ClassPosts").ToList();
        Assert.Equal(expected, routes.Count);
        Assert.All(routes, r => Assert.StartsWith("api/v1/classes/{classId:guid}/posts", r.AttributeRouteInfo!.Template));

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ToeicSpace.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName,
            "src/ApiGateways/ToeicSpace.ApiGateway/appsettings.json")), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var route = config.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").GetProperty("classroom-route");
        Assert.Equal("/classroom/{**catch-all}", route.GetProperty("Match").GetProperty("Path").GetString());
        Assert.Equal("/classroom", route.GetProperty("Transforms")[0].GetProperty("PathRemovePrefix").GetString());
    }
}
