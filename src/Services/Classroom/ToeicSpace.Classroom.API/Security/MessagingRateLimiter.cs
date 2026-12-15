using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Security;

public enum MessagingRateLimit { Send, Start }

/// <summary>Per-user limits; a short burst window and an hourly cap, both must allow the request.</summary>
public sealed class MessagingRateLimitOptions
{
    public const string Section = "Messaging:RateLimits";
    public int SendBurst { get; set; } = 20;
    public TimeSpan SendBurstWindow { get; set; } = TimeSpan.FromSeconds(10);
    public int SendHourly { get; set; } = 300;
    public int StartBurst { get; set; } = 10;
    public TimeSpan StartBurstWindow { get; set; } = TimeSpan.FromMinutes(1);
    public int StartHourly { get; set; } = 100;
}

/// <summary>
/// Limits sending and get-or-create per user id from the access token (never a client-supplied id). The state is
/// per process; the gateway's per-IP limit still applies in front of every instance.
/// </summary>
public sealed class MessagingRateLimiter : IDisposable
{
    public const string RetryAfterKey = "RetryAfterSeconds";
    private readonly PartitionedRateLimiter<Guid> send;
    private readonly PartitionedRateLimiter<Guid> start;

    public MessagingRateLimiter(IOptions<MessagingRateLimitOptions> options)
    {
        var o = options.Value;
        send = Build(o.SendBurst, o.SendBurstWindow, o.SendHourly);
        start = Build(o.StartBurst, o.StartBurstWindow, o.StartHourly);
    }

    private static PartitionedRateLimiter<Guid> Build(int burst, TimeSpan window, int hourly) =>
        PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<Guid, Guid>(user => RateLimitPartition.GetFixedWindowLimiter(user,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = burst, Window = window, QueueLimit = 0 })),
            PartitionedRateLimiter.Create<Guid, Guid>(user => RateLimitPartition.GetSlidingWindowLimiter(user,
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = hourly, Window = TimeSpan.FromHours(1), SegmentsPerWindow = 12, QueueLimit = 0
                })));

    /// <summary>Takes one permit or throws <c>rate_limited</c> (429), rendered as the usual Classroom ProblemDetails.</summary>
    public void Acquire(MessagingRateLimit kind, Guid userId)
    {
        using var lease = (kind == MessagingRateLimit.Send ? send : start).AttemptAcquire(userId);
        if (lease.IsAcquired) return;
        var error = new ClassRuleException("rate_limited",
            kind == MessagingRateLimit.Send ? "Too many messages; wait a moment and try again."
                : "Too many new conversations; wait a moment and try again.", StatusCodes.Status429TooManyRequests);
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            error.Data[RetryAfterKey] = Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds));
        throw error;
    }

    public void Dispose()
    {
        send.Dispose();
        start.Dispose();
    }
}

/// <summary>Applies <see cref="MessagingRateLimiter"/> after authentication, keyed by the caller's token subject.</summary>
public sealed class MessagingRateLimitAttribute : TypeFilterAttribute
{
    public MessagingRateLimitAttribute(MessagingRateLimit kind) : base(typeof(Filter))
    {
        Kind = kind;
        Arguments = [kind];
    }

    public MessagingRateLimit Kind { get; }

    private sealed class Filter(MessagingRateLimit kind, MessagingRateLimiter limiter) : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context) =>
            limiter.Acquire(kind, context.HttpContext.User.GetClassroomActor().UserId);

        public void OnActionExecuted(ActionExecutedContext context) { }
    }

    public static IServiceCollection AddMessagingRateLimits(IServiceCollection services, IConfiguration config)
    {
        services.Configure<MessagingRateLimitOptions>(config.GetSection(MessagingRateLimitOptions.Section));
        return services.AddSingleton<MessagingRateLimiter>();
    }
}
