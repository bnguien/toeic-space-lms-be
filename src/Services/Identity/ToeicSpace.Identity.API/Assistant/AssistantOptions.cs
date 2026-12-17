namespace ToeicSpace.Identity.API.Assistant;

/// <summary>
/// How the AI assistant (SeasonedAgents) reads TOEIC Space: it trades this key for a short read-only token.
/// Only the SHA-256 of the key is configured here (user-secrets / environment); the key lives in SeasonedAgents' vault.
/// The token request may name the admin the assistant works for (<see cref="AgentOnBehalf"/>): that value only
/// lands in the token's <c>act</c> claim for audit and never widens what the token may do.
/// </summary>
public sealed class AgentAccessOptions
{
    public const string SectionName = "AgentAccess";

    public string? KeySha256 { get; init; }

    /// <summary>Subject written into assistant tokens (not a real account).</summary>
    public Guid SubjectId { get; init; }

    public TimeSpan TokenLifetime { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Lifetime of delegated teacher tokens (scope agent.act). Capped at 5 minutes by the issuer.</summary>
    public TimeSpan ActTokenLifetime { get; init; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// Where the "Ask AI" panel of the admin area sends questions: SeasonedAgents' backend and its integration key.
/// </summary>
public sealed class SeasonedAgentsOptions
{
    public const string SectionName = "SeasonedAgents";

    public string? BaseUrl { get; init; }

    public string? ClientKey { get; init; }

    /// <summary>
    /// Integration key of the teacher lane ("TOEIC Space Teacher": ceiling <c>teacher</c>, only the teacher assistant
    /// ticked), written by SeasonedAgents' SetupToeicTeacher.py. The admin key cannot serve teachers: its agents are
    /// the admin specialists. Falls back to <see cref="ClientKey"/> when empty.
    /// </summary>
    public string? TeacherClientKey { get; init; }

    /// <summary>
    /// Prefix of SeasonedAgents' teacher door, relative to <see cref="BaseUrl"/>: the relay calls
    /// <c>{prefix}messages</c>, <c>{prefix}tasks/{id}</c>, <c>{prefix}approvals</c> and
    /// <c>{prefix}approvals/{id}/decide</c>. A teacher may only use that door on the SeasonedAgents side.
    /// </summary>
    public string TeacherPathPrefix { get; init; } = "teacher/";
}
