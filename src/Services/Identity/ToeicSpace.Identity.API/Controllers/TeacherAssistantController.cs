using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Identity.API.Assistant;
using ToeicSpace.Identity.API.Contracts;
using ToeicSpace.Identity.API.Security;
using ToeicSpace.Identity.Application.Interfaces.Persistence;

namespace ToeicSpace.Identity.API.Controllers;

/// <summary>
/// The teacher assistant widget: forwards the signed-in teacher's message to SeasonedAgents (lane "teacher") and lets
/// the widget follow the task and answer confirmations. SeasonedAgents receives the teacher as acting user with
/// acting role <c>teacher</c> and only shows that teacher's own tasks and approvals; ids sent by the browser are only
/// used in the SeasonedAgents path, never to pick another user. The browser never sees the integration key.
/// </summary>
[ApiController]
[Route("api/v1/teacher/assistant")]
[Authorize(Policy = AuthorizationPolicies.TeacherAssistantUse)]
[EnableRateLimiting(RateLimitPolicies.TeacherAssistant)]
[RequestSizeLimit(16_384)]
[Produces("application/json")]
public sealed partial class TeacherAssistantController : ControllerBase
{
    /// <summary>Blocks the widget can render (<c>[[chart:…]]</c>, <c>[[stat:…]]</c>). Fixed on the server.</summary>
    private static readonly string[] RenderBlocks = ["chart", "stat"];

    private readonly SeasonedAgentsClient _agents;
    private readonly SeasonedAgentsOptions _options;
    private readonly IUserRepository _users;
    private readonly IMemoryCache _cache;
    private readonly ILogger<TeacherAssistantController> _logger;

    public TeacherAssistantController(
        SeasonedAgentsClient agents,
        SeasonedAgentsOptions options,
        IUserRepository users,
        IMemoryCache cache,
        ILogger<TeacherAssistantController> logger)
    {
        _agents = agents;
        _options = options;
        _users = users;
        _cache = cache;
        _logger = logger;
    }

    [GeneratedRegex("^[A-Za-z0-9_:-]{1,64}$")]
    private static partial Regex SafeId();

    /// <summary>
    /// Sends a message. Returns SeasonedAgents' answer as is: a task id to poll, a clarifying question with
    /// <c>options</c>, or an immediate answer.
    /// </summary>
    [HttpPost("messages")]
    public Task<IActionResult> Ask([FromBody] TeacherAskRequest request, CancellationToken ct)
    {
        var text = TeacherAssistantContext.CleanText(request.Text);
        if (text.Length == 0)
        {
            return Task.FromResult<IActionResult>(ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["text"] = ["Nội dung tin nhắn không được để trống."] })));
        }

        return ForwardAsync(
            HttpMethod.Post,
            TeacherPath("messages"),
            new
            {
                text,
                context = TeacherAssistantContext.Build(request.Context),
                history = TeacherAssistantContext.History(request.History),
                render = RenderBlocks
            },
            ct);
    }

    /// <summary>Status and result of one of this teacher's tasks.</summary>
    [HttpGet("tasks/{taskId}")]
    public Task<IActionResult> GetTask(string taskId, CancellationToken ct)
        => SafeId().IsMatch(taskId)
            ? ForwardAsync(HttpMethod.Get, TeacherPath($"tasks/{taskId}"), null, ct)
            : Task.FromResult<IActionResult>(BadRequest());

    /// <summary>This teacher's pending confirmations.</summary>
    [HttpGet("approvals")]
    public Task<IActionResult> GetApprovals(CancellationToken ct)
        => ForwardAsync(HttpMethod.Get, TeacherPath("approvals"), null, ct);

    /// <summary>
    /// Approves or rejects one of this teacher's pending confirmations. An approve may carry the card's
    /// <c>edits</c> and <c>skip</c>; they are forwarded as they are (SeasonedAgents validates each edit against the
    /// card and answers 422 / 409 itself). The relay only caps their size: body 32 KB, 50 actions, 4000 characters per
    /// text value, plain values only; anything over is a 400 and nothing is forwarded.
    /// </summary>
    [HttpPost("approvals/{approvalId}/decide")]
    [RequestSizeLimit(2 * TeacherDecideRequest.MaxBodyBytes)]
    public Task<IActionResult> Decide(string approvalId, [FromBody] TeacherDecideRequest request, CancellationToken ct)
    {
        if (!SafeId().IsMatch(approvalId))
        {
            return Task.FromResult<IActionResult>(BadRequest());
        }

        var problem = DecideProblem(request, Request.ContentLength);
        if (problem is not null)
        {
            return Task.FromResult<IActionResult>(ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { [problem.Value.Field] = [problem.Value.Message] })));
        }

        var approved = request.Decision == "approve";
        var body = new Dictionary<string, object?>
        {
            ["approved"] = approved,
            ["decision"] = approved ? "approve" : "reject"
        };
        if (request.Edits is { Count: > 0 })
        {
            body["edits"] = request.Edits;
        }

        if (request.Skip is { Count: > 0 })
        {
            body["skip"] = request.Skip;
        }

        return ForwardAsync(HttpMethod.Post, TeacherPath($"approvals/{approvalId}/decide"), body, ct);
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,40}$")]
    private static partial Regex SafeKey();

    /// <summary>Why a decide body is refused before it reaches SeasonedAgents, or null.</summary>
    internal static (string Field, string Message)? DecideProblem(TeacherDecideRequest request, long? contentLength)
    {
        const string tooBig = "Yêu cầu quá lớn.";
        if (contentLength > TeacherDecideRequest.MaxBodyBytes)
        {
            return ("body", tooBig);
        }

        var edits = request.Edits ?? [];
        var skip = request.Skip ?? [];
        if (edits.Count > TeacherDecideRequest.MaxActions || skip.Count > TeacherDecideRequest.MaxActions)
        {
            return ("edits", $"Tối đa {TeacherDecideRequest.MaxActions} thao tác.");
        }

        if (skip.Any(key => key is null || !SafeKey().IsMatch(key)))
        {
            return ("skip", "Mã thao tác không hợp lệ.");
        }

        foreach (var (action, fields) in edits)
        {
            if (!SafeKey().IsMatch(action) || fields is null || fields.Count > TeacherDecideRequest.MaxActions)
            {
                return ("edits", "Mã thao tác không hợp lệ.");
            }

            foreach (var (key, value) in fields)
            {
                if (!SafeKey().IsMatch(key))
                {
                    return ("edits", "Tên ô sửa không hợp lệ.");
                }

                switch (value.ValueKind)
                {
                    case JsonValueKind.String when value.GetString()!.Length > TeacherDecideRequest.MaxTextLength:
                        return ("edits", $"Mỗi ô tối đa {TeacherDecideRequest.MaxTextLength} ký tự.");
                    case JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False
                        or JsonValueKind.Null:
                        break;
                    default:
                        return ("edits", "Mỗi ô chỉ nhận chữ, số hoặc đúng/sai.");
                }
            }
        }

        var size = JsonSerializer.SerializeToUtf8Bytes(new { request.Decision, edits, skip }).Length;
        return size > TeacherDecideRequest.MaxBodyBytes ? ("body", tooBig) : null;
    }

    private string TeacherPath(string path)
    {
        var prefix = (_options.TeacherPathPrefix ?? string.Empty).Trim().TrimStart('/');
        if (prefix.Length > 0 && !prefix.EndsWith('/'))
        {
            prefix += "/";
        }

        return prefix + path;
    }

    private async Task<IActionResult> ForwardAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        if (!_agents.TeacherEnabled)
        {
            return NotConfigured();
        }

        var teacher = await ResolveActingTeacherAsync(ct);
        if (teacher is null)
        {
            return Unauthorized();
        }

        try
        {
            return Relay(await _agents.SendAsync(method, path, body, teacher, ct));
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(error, "SeasonedAgents is unreachable");
            return Unreachable();
        }
    }

    /// <summary>The signed-in teacher (from the token subject only), sent in the acting headers.</summary>
    private async Task<ActingUser?> ResolveActingTeacherAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var userId))
        {
            return null;
        }

        var email = await _cache.GetOrCreateAsync($"assistant:email:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var user = await _users.GetByIdAsync(userId, ct);
            return user?.Email;
        }) ?? string.Empty;

        return new ActingUser(userId.ToString(), email, ActingRoles.Teacher);
    }

    private static ContentResult Relay(AssistantReply reply)
        => new()
        {
            StatusCode = reply.Status >= 500 ? StatusCodes.Status502BadGateway : reply.Status,
            Content = reply.Body,
            ContentType = "application/json"
        };

    private ObjectResult NotConfigured()
        => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Trợ lý AI chưa được cấu hình.");

    private ObjectResult Unreachable()
        => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Trợ lý AI đang không kết nối được.");
}
