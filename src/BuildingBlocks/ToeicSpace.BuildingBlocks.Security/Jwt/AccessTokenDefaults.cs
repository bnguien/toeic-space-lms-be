using Microsoft.IdentityModel.Tokens;

namespace ToeicSpace.BuildingBlocks.Security.Jwt;

/// <summary>
/// Contract shared by the Identity service (issuer) and every service that validates access tokens.
/// </summary>
public static class AccessTokenDefaults
{
    public const string SectionName = "Jwt";

    /// <summary>
    /// Access tokens are signed with ECDSA P-256 so only the Identity service holds the signing key.
    /// </summary>
    public const string Algorithm = SecurityAlgorithms.EcdsaSha256;

    /// <summary>
    /// JWT "typ" header (RFC 9068). Tokens of any other type are rejected.
    /// </summary>
    public const string TokenType = "at+jwt";

    public const string SubjectClaim = "sub";

    public const string RoleClaim = "role";

    public const string ScopeClaim = "scope";

    /// <summary>
    /// Scope of tokens issued to the AI assistant (SeasonedAgents). Every service refuses such a token on any
    /// method other than GET / HEAD, so the assistant can read figures but never change data.
    /// </summary>
    public const string AgentReadScope = "agent.read";

    /// <summary>
    /// Scope of delegated tokens the AI assistant obtains on behalf of a teacher. The token is the teacher (sub, role
    /// Teacher), so the usual policies and class-access checks apply; on top of that every service accepts it on
    /// GET / HEAD and on the writes listed in <c>AgentAccess:ActAllowlist</c> only. DELETE is never allowed.
    /// </summary>
    public const string AgentActScope = "agent.act";

    /// <summary>
    /// RFC 8693 actor claim. On agent.act tokens it is the JSON object <c>{ "sub": &lt;agent subject&gt; }</c>; on
    /// agent.read tokens it is the audit string from X-On-Behalf-Of.
    /// </summary>
    public const string ActorClaim = "act";

    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);
}
