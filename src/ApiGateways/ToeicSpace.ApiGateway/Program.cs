using ToeicSpace.BuildingBlocks.Security.Http;
using System.Threading.RateLimiting;
using ToeicSpace.BuildingBlocks.Security.Extensions;
using ToeicSpace.BuildingBlocks.Security.Agents;

const string CsrfHeaderName = "X-CSRF-Protection";

string[] credentialEndpoints =
[
    "/identity/api/auth/login",
    "/identity/api/auth/register",
    "/identity/api/auth/verify-email",
    "/identity/api/auth/resend-verification",
    "/identity/api/v1/auth/password-reset/otp",
    "/identity/api/v1/auth/password-reset/verify",
    "/identity/api/v1/auth/password-reset/confirm",
    "/identity/api/v1/auth/change-password",
    "/identity/api/v1/auth/change-password/otp"
];

var builder = WebApplication.CreateBuilder(args);

// SignalR browser transports can include credentials in the request query.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Yarp.ReverseProxy.Forwarder.HttpForwarder", LogLevel.Warning);

if (builder.Configuration.GetValue<bool>("NotificationReplicaB"))
{
    const string cluster = "ReverseProxy:Clusters:notification-cluster:";
    builder.Configuration[cluster + "Destinations:destination2:Address"] = "http://notification-api-b:8080/";
    builder.Configuration[cluster + "SessionAffinity:Enabled"] = "true";
    builder.Configuration[cluster + "SessionAffinity:Policy"] = "Cookie";
    builder.Configuration[cluster + "SessionAffinity:AffinityKeyName"] = "NotificationAffinity";
}

var classroomPreview = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
    || string.Equals(Environment.GetEnvironmentVariable("CLASSROOM_POSTS_ENABLED"), "true", StringComparison.OrdinalIgnoreCase);
if (classroomPreview)
{
    const string route = "ReverseProxy:Routes:classroom-hub:";
    builder.Configuration[route + "ClusterId"] = "classroom-cluster";
    builder.Configuration[route + "Match:Path"] = "/hubs/classroom/{**catch-all}";
    builder.Configuration[route + "Transforms:0:X-Forwarded"] = "Set";
}

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?? [];

builder.Services.AddKestrelHardening();
builder.Services.AddTrustedForwardedHeaders(builder.Configuration);

// Only listed origins may call the API with credentials. The browser app is normally
// served from the same origin (reverse proxy), which needs no CORS at all.
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length == 0)
        {
            return;
        }

        policy.WithOrigins(allowedOrigins)
            .WithHeaders("Content-Type", "Authorization", CsrfHeaderName, "X-Requested-With", "X-SignalR-User-Agent")
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .AllowCredentials()
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
    });
});

// Assistant calls (verified agent.act tokens) all come from the SeasonedAgents host: limit them per teacher, with a
// per-address backstop, instead of letting every teacher share that host's per-IP budget. Null = per-IP only.
var agentTraffic = AgentTrafficPartition.FromConfiguration(builder.Configuration);

// Edge limits per client IP. Services apply their own, finer limits behind this.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            httpContext.Items[AgentTrafficPartition.SubjectItem] is string teacher && agentTraffic is not null
                ? RateLimitPartition.GetFixedWindowLimiter(
                    $"agent:{teacher}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = agentTraffic.PermitPerTeacher,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    })
                : RateLimitPartition.GetFixedWindowLimiter(
                    $"all:{httpContext.Connection.RemoteIpAddress}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 300,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    })),
        PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            httpContext.Items.ContainsKey(AgentTrafficPartition.SubjectItem) && agentTraffic is not null
                ? RateLimitPartition.GetFixedWindowLimiter(
                    $"agent-address:{httpContext.Connection.RemoteIpAddress}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = agentTraffic.PermitPerAddress,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    })
                : RateLimitPartition.GetNoLimiter("unlimited")),
        PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            credentialEndpoints.Any(endpoint =>
                httpContext.Request.Path.Equals(endpoint, StringComparison.OrdinalIgnoreCase))
                ? RateLimitPartition.GetFixedWindowLimiter(
                    $"credentials:{httpContext.Connection.RemoteIpAddress}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    })
                : RateLimitPartition.GetNoLimiter("unlimited")));
});

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseForwardedHeaders();

// Raise the gateway body limit for Classroom multipart uploads.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) &&
        context.Request.Path.StartsWithSegments("/classroom/api/v1/classes") &&
        context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
    {
        var path = context.Request.Path.Value!.TrimEnd('/');
        if (path.Contains("/assignments/", StringComparison.OrdinalIgnoreCase) &&
            (path.EndsWith("/attachments", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith("/submission-files", StringComparison.OrdinalIgnoreCase)))
        {
            // 500 MiB file plus multipart overhead, matching Classroom.
            limit.MaxRequestBodySize = 501L * 1024 * 1024;
        }
        else if (path.EndsWith("/materials/uploads", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith("/posts/uploads", StringComparison.OrdinalIgnoreCase))
        {
            limit.MaxRequestBodySize = 55_000_000;
        }
    }

    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// News covers (Content service) are public, content-addressed images: keep their long cache headers.
app.UseSecurityHeaders(new SecurityHeadersOptions
{
    ExcludedPathPrefixes = ["/swagger", "/content/api/v1/news/covers"]
});

app.UseCors();

if (agentTraffic is not null)
{
    app.Use(async (context, next) =>
    {
        var teacher = await agentTraffic.DelegatedSubjectAsync(context.Request.Headers.Authorization.ToString());
        if (teacher is not null)
        {
            context.Items[AgentTrafficPartition.SubjectItem] = teacher;
        }

        await next();
    });
}

app.UseRateLimiter();

// Strip service credentials at the public boundary before any proxy request is built.
app.Use(async (context, next) =>
{
    context.Request.Headers.Remove("X-Internal-Api-Key");
    var segments = Uri.UnescapeDataString(context.Request.Path.Value ?? "")
        .Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (!classroomPreview && segments.FirstOrDefault()?.Equals("classroom", StringComparison.OrdinalIgnoreCase) == true &&
        (context.Request.Path.StartsWithSegments("/classroom/hubs/classroom") ||
         (segments.Length >= 6 && segments[2].Equals("v1", StringComparison.OrdinalIgnoreCase) &&
          segments[3].Equals("classes", StringComparison.OrdinalIgnoreCase) && segments[5].Equals("posts", StringComparison.OrdinalIgnoreCase))))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    if (segments.Any(segment => string.Equals(segment, "internal", StringComparison.OrdinalIgnoreCase)))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});

app.MapReverseProxy();

app.Run();
