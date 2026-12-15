using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Security.Jwt;

namespace ToeicSpace.BuildingBlocks.Security.Agents;

/// <summary>Settings of <see cref="AgentIdempotencyMiddleware"/> (<c>AgentAccess:IdempotencyTtl</c>).</summary>
public sealed class AgentIdempotencyOptions
{
    public const string TtlKey = "AgentAccess:IdempotencyTtl";

    public TimeSpan Ttl { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Responses larger than this are passed through but not remembered.</summary>
    public int MaxStoredResponseBytes { get; init; } = 256 * 1024;

    public static AgentIdempotencyOptions FromConfiguration(IConfiguration configuration)
        => TimeSpan.TryParse(configuration[TtlKey], out var ttl) && ttl > TimeSpan.Zero && ttl <= TimeSpan.FromDays(1)
            ? new AgentIdempotencyOptions { Ttl = ttl }
            : new AgentIdempotencyOptions();
}

/// <summary>
/// Honours <c>Idempotency-Key</c> on agent.act writes: the first successful (2xx) response for a key is remembered
/// for <see cref="AgentIdempotencyOptions.Ttl"/> and replayed for a repeated request with the same key, so a retried
/// assistant call never creates a second assignment, post or session.
/// <list type="bullet">
/// <item>Scope: teacher (sub) + method + route template + concrete path + key, so the same key on another class is a
/// new request (it must not replay the first class's response). Other tokens and requests without the header are
/// untouched.</item>
/// <item>Same key with a different body: 422 <c>idempotency_key_reused</c>. Same key while the first call is still
/// running: 409 <c>idempotency_in_progress</c>.</item>
/// <item>Failed calls (non-2xx) are not remembered, so they can be retried with the same key.</item>
/// <item>Store: the registered <see cref="IDistributedCache"/> (Redis where the service configures it, otherwise the
/// in-process memory cache). In-flight detection is per instance.</item>
/// </list>
/// Must run after authentication and authorization (see <see cref="AgentIdempotencyExtensions.UseAgentIdempotency"/>).
/// </summary>
public sealed partial class AgentIdempotencyMiddleware(
    RequestDelegate next,
    IDistributedCache cache,
    AgentIdempotencyOptions options,
    ILogger<AgentIdempotencyMiddleware> logger)
{
    public const string HeaderName = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";
    public const string ReusedCode = "idempotency_key_reused";
    public const string InProgressCode = "idempotency_in_progress";
    public const string InvalidCode = "invalid_idempotency_key";

    private const int MaxRequestBodyBytes = 1024 * 1024;

    private readonly ConcurrentDictionary<string, byte> _inFlight = new();

    [GeneratedRegex("^[A-Za-z0-9_.:-]{8,128}$")]
    private static partial Regex SafeKey();

    public async Task InvokeAsync(HttpContext http)
    {
        var request = http.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            || http.User.FindFirst(AccessTokenDefaults.ScopeClaim)?.Value != AccessTokenDefaults.AgentActScope
            || !request.Headers.TryGetValue(HeaderName, out var values))
        {
            await next(http);
            return;
        }

        var key = values.Count == 1 ? values[0] : null;
        if (key is null || !SafeKey().IsMatch(key))
        {
            await WriteProblemAsync(http, StatusCodes.Status400BadRequest, InvalidCode,
                $"{HeaderName} must be 8-128 characters of A-Z, a-z, 0-9, '_', '.', ':' or '-'.");
            return;
        }

        var bodyHash = await HashBodyAsync(request);
        if (bodyHash is null)
        {
            await next(http);
            return;
        }

        var template = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? request.Path.Value ?? "";
        var subject = http.User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value ?? "";
        var path = (request.Path.Value ?? "").TrimEnd('/').ToLowerInvariant();
        var cacheKey = "agent-idem:" + Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"{subject}\n{request.Method.ToUpperInvariant()}\n{template}\n{path}\n{key}")));

        var stored = await ReadAsync(cacheKey, http.RequestAborted);
        if (stored is not null)
        {
            if (stored.BodyHash != bodyHash)
            {
                await WriteProblemAsync(http, StatusCodes.Status422UnprocessableEntity, ReusedCode,
                    $"This {HeaderName} was already used for a different request.");
                return;
            }

            logger.LogInformation("Agent write replayed for {Route} on behalf of {Subject}", template, subject);
            await ReplayAsync(http, stored);
            return;
        }

        if (!_inFlight.TryAdd(cacheKey, 0))
        {
            await WriteProblemAsync(http, StatusCodes.Status409Conflict, InProgressCode,
                $"A request with this {HeaderName} is still running.");
            return;
        }

        try
        {
            await ExecuteAndRememberAsync(http, cacheKey, bodyHash);
        }
        finally
        {
            _inFlight.TryRemove(cacheKey, out _);
        }
    }

    private async Task ExecuteAndRememberAsync(HttpContext http, string cacheKey, string bodyHash)
    {
        var original = http.Response.Body;
        await using var buffer = new MemoryStream();
        http.Response.Body = buffer;
        try
        {
            await next(http);
        }
        finally
        {
            http.Response.Body = original;
        }

        buffer.Position = 0;
        if (http.Response.StatusCode is >= 200 and < 300 && buffer.Length <= options.MaxStoredResponseBytes)
        {
            var entry = new StoredResponse(
                bodyHash,
                http.Response.StatusCode,
                http.Response.ContentType,
                http.Response.Headers.Location.ToString() is { Length: > 0 } location ? location : null,
                Convert.ToBase64String(buffer.ToArray()));
            try
            {
                await cache.SetAsync(cacheKey, JsonSerializer.SerializeToUtf8Bytes(entry),
                    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = options.Ttl },
                    CancellationToken.None);
            }
            catch (Exception error)
            {
                // The write itself succeeded; losing the dedupe entry must not turn it into an error.
                logger.LogWarning(error, "Could not remember the agent write for idempotency");
            }
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(original, http.RequestAborted);
    }

    private async Task<StoredResponse?> ReadAsync(string cacheKey, CancellationToken ct)
    {
        try
        {
            var bytes = await cache.GetAsync(cacheKey, ct);
            return bytes is null ? null : JsonSerializer.Deserialize<StoredResponse>(bytes);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning(error, "Could not read the agent idempotency store");
            return null;
        }
    }

    /// <summary>SHA-256 of the request body (buffered and rewound), or null when it is too large to buffer.</summary>
    private static async Task<string?> HashBodyAsync(HttpRequest request)
    {
        if (request.ContentLength > MaxRequestBodyBytes)
        {
            return null;
        }

        request.EnableBuffering(bufferThreshold: 64 * 1024, bufferLimit: MaxRequestBodyBytes);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, request.HttpContext.RequestAborted)) > 0)
        {
            sha.AppendData(chunk, 0, read);
        }

        request.Body.Position = 0;
        return Convert.ToHexString(sha.GetHashAndReset());
    }

    private static async Task ReplayAsync(HttpContext http, StoredResponse stored)
    {
        http.Response.StatusCode = stored.Status;
        if (stored.ContentType is not null)
        {
            http.Response.ContentType = stored.ContentType;
        }

        if (stored.Location is not null)
        {
            http.Response.Headers.Location = stored.Location;
        }

        http.Response.Headers[ReplayedHeader] = "true";
        var body = Convert.FromBase64String(stored.Body);
        await http.Response.Body.WriteAsync(body, http.RequestAborted);
    }

    private static Task WriteProblemAsync(HttpContext http, int status, string code, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = status switch { 400 => "Bad Request", 409 => "Conflict", _ => "Unprocessable Entity" },
            Detail = detail,
            Instance = http.Request.Path
        };
        problem.Extensions["code"] = code;
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null, "application/problem+json");
    }

    private sealed record StoredResponse(string BodyHash, int Status, string? ContentType, string? Location, string Body);
}

public static class AgentIdempotencyExtensions
{
    /// <summary>Adds <see cref="AgentIdempotencyMiddleware"/>. Call after UseAuthentication and UseAuthorization.</summary>
    public static IApplicationBuilder UseAgentIdempotency(this IApplicationBuilder app)
        => app.UseMiddleware<AgentIdempotencyMiddleware>();
}
