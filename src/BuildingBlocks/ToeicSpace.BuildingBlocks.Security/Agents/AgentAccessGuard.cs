using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Security.Jwt;

namespace ToeicSpace.BuildingBlocks.Security.Agents;

public enum AgentAccessDecision
{
    /// <summary>Not an assistant token, or an assistant read: nothing to add to normal authorization.</summary>
    NotRestricted,

    /// <summary>An agent.act write on an allowlisted endpoint: normal (teacher) authorization still decides.</summary>
    AllowedWrite,

    /// <summary>agent.read on anything but GET/HEAD (unchanged rule: authentication fails, 401).</summary>
    ReadOnlyViolation,

    /// <summary>agent.act outside the allowlist, a DELETE, or a real-time hub: 403 agent_action_not_allowed.</summary>
    ActionNotAllowed
}

/// <summary>
/// What an assistant token may do, decided once the token is valid and the endpoint is selected (routing runs before
/// authentication). Wired into <c>JwtBearerEvents.OnTokenValidated</c> by
/// <see cref="Extensions.JwtAuthenticationExtensions.AddToeicSpaceJwtAuthentication"/>, so every service applies it.
/// </summary>
public static class AgentAccessGuard
{
    public const string NotAllowedCode = "agent_action_not_allowed";

    /// <summary>HttpContext item set when an agent.act request was refused, so the challenge answers 403.</summary>
    public const string DeniedItem = "toeicspace.agent.denied";

    public const string LoggerCategory = "ToeicSpace.Security.AgentAccess";

    public static AgentAccessDecision Evaluate(ClaimsPrincipal? principal, HttpContext http, AgentActAllowlist allowlist)
    {
        var scope = principal?.FindFirst(AccessTokenDefaults.ScopeClaim)?.Value;
        var method = http.Request.Method;
        var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);

        if (scope == AccessTokenDefaults.AgentReadScope)
        {
            return isRead ? AgentAccessDecision.NotRestricted : AgentAccessDecision.ReadOnlyViolation;
        }

        if (scope != AccessTokenDefaults.AgentActScope)
        {
            return AgentAccessDecision.NotRestricted;
        }

        var endpoint = http.GetEndpoint();

        // A hub connection is a GET that then carries arbitrary invocations: never for an assistant.
        if (endpoint?.Metadata.GetMetadata<HubMetadata>() is not null)
        {
            return AgentAccessDecision.ActionNotAllowed;
        }

        if (isRead)
        {
            return AgentAccessDecision.NotRestricted;
        }

        var template = (endpoint as RouteEndpoint)?.RoutePattern.RawText;
        return allowlist.IsAllowed(method, template)
            ? AgentAccessDecision.AllowedWrite
            : AgentAccessDecision.ActionNotAllowed;
    }

    /// <summary>The agent subject of an agent.act token (<c>act.sub</c>), or the raw <c>act</c> value.</summary>
    public static string? ActorOf(ClaimsPrincipal? principal)
    {
        var value = principal?.FindFirst(AccessTokenDefaults.ActorClaim)?.Value;
        if (string.IsNullOrWhiteSpace(value) || !value.TrimStart().StartsWith('{'))
        {
            return value;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.TryGetProperty(AccessTokenDefaults.SubjectClaim, out var sub)
                && sub.ValueKind == JsonValueKind.String
                    ? sub.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Audit line for an agent.act write or refusal.</summary>
    public static void Log(HttpContext http, ClaimsPrincipal? principal, AgentAccessDecision decision)
    {
        if (decision is not (AgentAccessDecision.AllowedWrite or AgentAccessDecision.ActionNotAllowed))
        {
            return;
        }

        var logger = http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger(LoggerCategory);
        if (logger is null)
        {
            return;
        }

        var template = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? http.Request.Path.Value;
        var subject = principal?.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value;
        var actor = ActorOf(principal);

        if (decision == AgentAccessDecision.AllowedWrite)
        {
            logger.LogInformation(
                "Agent write {Method} {Route} by agent {Actor} on behalf of {Subject}",
                http.Request.Method, template, actor, subject);
        }
        else
        {
            logger.LogWarning(
                "Agent action refused {Method} {Route} by agent {Actor} on behalf of {Subject}",
                http.Request.Method, template, actor, subject);
        }
    }

    /// <summary>Writes the services' standard problem shape: 403 with <c>code = agent_action_not_allowed</c>.</summary>
    public static Task WriteNotAllowedAsync(HttpContext http)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = "The assistant is not allowed to perform this action.",
            Instance = http.Request.Path
        };
        problem.Extensions["code"] = NotAllowedCode;

        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return http.Response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null, "application/problem+json");
    }
}
