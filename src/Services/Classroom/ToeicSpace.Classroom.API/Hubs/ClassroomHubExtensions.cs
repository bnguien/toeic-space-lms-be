using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Connections;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;

namespace ToeicSpace.Classroom.API.Hubs;

public static class ClassroomHubExtensions
{
    public static void AddClassroomHub(this WebApplicationBuilder builder)
    {
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        if (!ClassroomDbContext.PostsEnabled(builder.Environment)) return;
        builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Events.OnMessageReceived = context =>
            {
                var request = context.Request;
                if (request.Path.Equals(ClassroomHub.Path, StringComparison.OrdinalIgnoreCase) &&
                    !request.Headers.ContainsKey("Authorization") &&
                    request.Query.TryGetValue("access_token", out var token) && token.Count == 1)
                {
                    context.Token = token[0];
                    request.Query = new QueryCollection(request.Query
                        .Where(x => !x.Key.Equals("access_token", StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase));
                }
                return Task.CompletedTask;
            };
            var previous = options.Events.OnTokenValidated;
            options.Events.OnTokenValidated = async context =>
            {
                await previous(context);
                if (!context.Request.Path.StartsWithSegments(ClassroomHub.Path)) return;
                try
                {
                    _ = context.Principal!.GetClassroomActor();
                    if (context.Principal!.FindFirst(AccessTokenDefaults.ScopeClaim)?.Value == AccessTokenDefaults.AgentReadScope)
                        context.Fail("Invalid classroom scope.");
                }
                catch (ClassRuleException) { context.Fail("Invalid classroom identity."); }
            };
        });
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<ClassroomRealtime>();
        builder.Services.AddSingleton<IClassroomRealtime>(s => s.GetRequiredService<ClassroomRealtime>());
        builder.Services.AddHostedService(s => s.GetRequiredService<ClassroomRealtime>());
    }

    public static void MapClassroomHub(this WebApplication app)
    {
        if (ClassroomDbContext.PostsEnabled(app.Environment))
            app.MapHub<ClassroomHub>(ClassroomHub.Path, options =>
            {
                options.CloseOnAuthenticationExpiration = true;
                options.Transports = HttpTransportType.WebSockets | HttpTransportType.LongPolling;
            });
        else
        {
            app.Logger.LogInformation("Classroom Posts and ClassroomHub disabled");
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments(ClassroomHub.Path))
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                else await next();
            });
        }
    }
}
