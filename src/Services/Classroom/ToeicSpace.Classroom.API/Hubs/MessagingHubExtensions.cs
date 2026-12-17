using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Connections;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Hubs;

public static class MessagingHubExtensions
{
    /// <summary>
    /// Registers MessagingHub in every environment. The JWT hooks are chained after any existing ones (ClassroomHub's),
    /// so both hubs read <c>access_token</c> from the query only on their own path.
    /// </summary>
    public static void AddMessagingHub(this WebApplicationBuilder builder)
    {
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Events ??= new JwtBearerEvents();
            var received = options.Events.OnMessageReceived;
            options.Events.OnMessageReceived = async context =>
            {
                await received(context);
                var request = context.Request;
                if (context.Token == null && request.Path.Equals(MessagingHub.Path, StringComparison.OrdinalIgnoreCase) &&
                    !request.Headers.ContainsKey("Authorization") &&
                    request.Query.TryGetValue("access_token", out var token) && token.Count == 1)
                {
                    context.Token = token[0];
                    request.Query = new QueryCollection(request.Query
                        .Where(x => !x.Key.Equals("access_token", StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase));
                }
            };
            var validated = options.Events.OnTokenValidated;
            options.Events.OnTokenValidated = async context =>
            {
                await validated(context);
                if (context.Result?.Failure != null || !context.Request.Path.StartsWithSegments(MessagingHub.Path)) return;
                try
                {
                    _ = context.Principal!.GetClassroomActor();
                    if (context.Principal!.FindFirst(AccessTokenDefaults.ScopeClaim)?.Value == AccessTokenDefaults.AgentReadScope)
                        context.Fail("Invalid messaging scope.");
                }
                catch (ClassRuleException) { context.Fail("Invalid messaging identity."); }
            };
        });
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<MessagingRealtime>();
        builder.Services.AddSingleton<IMessagingRealtime>(s => s.GetRequiredService<MessagingRealtime>());
        builder.Services.AddHostedService(s => s.GetRequiredService<MessagingRealtime>());
    }

    public static void MapMessagingHub(this WebApplication app) =>
        app.MapHub<MessagingHub>(MessagingHub.Path, options =>
        {
            options.CloseOnAuthenticationExpiration = true;
            options.Transports = HttpTransportType.WebSockets | HttpTransportType.LongPolling;
        });
}
