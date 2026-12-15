using System.Text.RegularExpressions;

namespace ToeicSpace.Identity.API.Assistant;

/// <summary>
/// Optional "on behalf of" headers of <c>POST api/v1/agent/token</c>.
/// <list type="bullet">
/// <item>No role or <c>admin</c>: SeasonedAgents names the admin it is working for; the value is copied into the
/// token's <c>act</c> claim for audit only and never decides what the token may do (the token is always role Admin,
/// scope agent.read, GET/HEAD only). See <see cref="TryParse"/>.</item>
/// <item><c>teacher</c>: a delegated token for that teacher (scope agent.act). The id must be a GUID and the account
/// is checked by the controller. See <see cref="IsTeacher"/> and <see cref="TryParseTeacher"/>.</item>
/// </list>
/// </summary>
public static partial class AgentOnBehalf
{
    public const string OfHeader = "X-On-Behalf-Of";

    public const string RoleHeader = "X-On-Behalf-Role";

    /// <summary>The role of the read-only (agent.read) path.</summary>
    public const string AdminRole = "admin";

    /// <summary>The role of the delegated (agent.act) path.</summary>
    public const string TeacherRole = "teacher";

    public const int MaxLength = 64;

    [GeneratedRegex("^[A-Za-z0-9_:-]{1,64}$")]
    private static partial Regex SafeActor();

    /// <summary>
    /// Validates the two headers. Returns false with an error message (for a 400) when a value is malformed;
    /// otherwise <paramref name="actor"/> is the value for the <c>act</c> claim, or null when no header was sent.
    /// </summary>
    public static bool TryParse(string? onBehalfOf, string? onBehalfRole, out string? actor, out string? error)
    {
        actor = null;
        error = null;

        if (onBehalfOf is null && onBehalfRole is null)
        {
            return true;
        }

        if (onBehalfOf is null || !SafeActor().IsMatch(onBehalfOf))
        {
            error = $"{OfHeader} must be 1-{MaxLength} characters of A-Z, a-z, 0-9, '_', ':' or '-'.";
            return false;
        }

        if (onBehalfRole is not null && !string.Equals(onBehalfRole.Trim(), AdminRole, StringComparison.OrdinalIgnoreCase))
        {
            error = $"{RoleHeader} must be '{AdminRole}' or '{TeacherRole}'.";
            return false;
        }

        actor = onBehalfOf;
        return true;
    }

    /// <summary>True when the request asks for a delegated teacher token.</summary>
    public static bool IsTeacher(string? onBehalfRole)
        => string.Equals(onBehalfRole?.Trim(), TeacherRole, StringComparison.OrdinalIgnoreCase);

    /// <summary>Validates X-On-Behalf-Of for the teacher path: it must be the teacher's user id (a GUID).</summary>
    public static bool TryParseTeacher(string? onBehalfOf, out Guid teacherId, out string? error)
    {
        error = null;
        if (onBehalfOf is not null && onBehalfOf.Length <= MaxLength && Guid.TryParse(onBehalfOf, out teacherId)
            && teacherId != Guid.Empty)
        {
            return true;
        }

        teacherId = Guid.Empty;
        error = $"{OfHeader} must be the teacher's user id (a GUID) when {RoleHeader} is '{TeacherRole}'.";
        return false;
    }
}
