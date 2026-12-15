using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ToeicSpace.Identity.API.Assistant;
using ToeicSpace.Identity.API.Security;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Interfaces.Security;
using ToeicSpace.Identity.Application.Mappings;
using ToeicSpace.Identity.Domain.Enums;

namespace ToeicSpace.Identity.API.Controllers;

/// <summary>
/// The AI assistant trades its access key for a short token. By default (or <c>X-On-Behalf-Role: admin</c>) it is the
/// read-only admin token (scope agent.read). With <c>X-On-Behalf-Role: teacher</c> it is a delegated token for that
/// teacher (scope agent.act, at most 5 minutes). Disabled (404) until AgentAccess:KeySha256 and AgentAccess:SubjectId
/// are configured.
/// </summary>
[ApiController]
[Route("api/v1/agent")]
[Produces("application/json")]
public sealed class AgentController : ControllerBase
{
    private const int MaxKeyLength = 200;

    private readonly IAccessTokenIssuer _issuer;
    private readonly IUserRepository _users;
    private readonly AgentAccessOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AgentController> _logger;

    public AgentController(
        IAccessTokenIssuer issuer,
        IUserRepository users,
        AgentAccessOptions options,
        TimeProvider timeProvider,
        ILogger<AgentController> logger)
    {
        _issuer = issuer;
        _users = users;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Issues a read-only assistant token, or a delegated teacher token.</summary>
    /// <param name="key">The assistant access key (X-Agent-Key); only its SHA-256 is configured here.</param>
    /// <param name="onBehalfOf">
    /// Optional X-On-Behalf-Of: ID of the person the assistant works for, 1-64 characters of
    /// <c>[A-Za-z0-9_:-]</c>. Copied into the token's <c>act</c> claim for audit only and never trusted for
    /// authorization: the token stays role Admin with scope agent.read (GET/HEAD only) whatever the value.
    /// </param>
    /// <param name="onBehalfRole">
    /// Optional X-On-Behalf-Role: <c>admin</c> (read-only token, as without the header) or <c>teacher</c>. With
    /// <c>teacher</c>, X-On-Behalf-Of must be the teacher's user id; the account must exist, be active and have role
    /// Teacher, and the token is that teacher (role Teacher, scope agent.act, <c>act.sub</c> = the agent subject).
    /// Requires X-On-Behalf-Of.
    /// </param>
    /// <response code="200"><c>{ accessToken, expiresAt }</c>.</response>
    /// <response code="400">X-On-Behalf-Of or X-On-Behalf-Role is malformed.</response>
    /// <response code="401">Missing or wrong key.</response>
    /// <response code="403">Teacher path: the user does not exist, is not active or is not a teacher.</response>
    /// <response code="404">Assistant access is not configured.</response>
    [HttpPost("token")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Credentials)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> IssueToken(
        [FromHeader(Name = "X-Agent-Key")] string? key,
        [FromHeader(Name = AgentOnBehalf.OfHeader)] string? onBehalfOf,
        [FromHeader(Name = AgentOnBehalf.RoleHeader)] string? onBehalfRole,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.KeySha256) || _options.SubjectId == Guid.Empty)
        {
            return NotFound();
        }

        byte[] expected;
        try
        {
            expected = Convert.FromHexString(_options.KeySha256.Trim());
        }
        catch (FormatException)
        {
            return NotFound();
        }

        if (string.IsNullOrEmpty(key) || key.Length > MaxKeyLength
            || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(key)), expected))
        {
            return Unauthorized();
        }

        // Checked after the key, so an unauthenticated caller learns nothing about the header rules.
        if (AgentOnBehalf.IsTeacher(onBehalfRole))
        {
            return await IssueForTeacherAsync(onBehalfOf, cancellationToken);
        }

        if (!AgentOnBehalf.TryParse(onBehalfOf, onBehalfRole, out var actor, out var error))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Bad Request", detail: error);
        }

        var token = _issuer.IssueForAgent(_options.SubjectId, _timeProvider.GetUtcNow(), _options.TokenLifetime, actor);

        if (actor is not null)
        {
            _logger.LogInformation("Assistant token issued on behalf of {Actor}", actor);
        }

        return Ok(new { accessToken = token.Token, expiresAt = token.ExpiresAt });
    }

    private async Task<IActionResult> IssueForTeacherAsync(string? onBehalfOf, CancellationToken cancellationToken)
    {
        if (!AgentOnBehalf.TryParseTeacher(onBehalfOf, out var teacherId, out var error))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Bad Request", detail: error);
        }

        // The same answer for unknown, inactive and non-teacher accounts.
        var user = await _users.GetByIdAsync(teacherId, cancellationToken);
        if (user is null || user.Role != UserRole.Teacher || !user.CanSignIn())
        {
            _logger.LogWarning("Delegated assistant token refused for {TeacherId}", teacherId);
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "The assistant cannot act for this user.");
        }

        var token = _issuer.IssueForTeacherDelegate(
            teacherId, _options.SubjectId, _timeProvider.GetUtcNow(), _options.ActTokenLifetime);

        _logger.LogInformation(
            "Delegated assistant token issued for teacher {TeacherId} to agent {AgentSubject}",
            teacherId,
            _options.SubjectId);

        return Ok(new { accessToken = token.Token, expiresAt = token.ExpiresAt });
    }
}
