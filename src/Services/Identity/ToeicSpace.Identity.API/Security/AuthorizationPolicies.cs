namespace ToeicSpace.Identity.API.Security;

public static class AuthorizationPolicies
{
    /// <summary>
    /// Can read the analytics endpoints (aggregates over accounts and sign-ins). The AI analyst calls them with a
    /// short-lived Admin token carrying scope agent.read, which is rejected on anything but GET/HEAD.
    /// </summary>
    public const string AnalyticsReader = "identity.analytics.read";

    /// <summary>Role names issued by the Identity service (see UserRole).</summary>
    public static readonly string[] AnalyticsReaderRoles = ["Admin"];

    public const string AccountSelf = "identity.account.self";
    public const string AssistantUse = "identity.assistant.use";

    /// <summary>
    /// The teacher assistant widget: a signed-in Teacher with a normal session token. Assistant tokens (any
    /// <c>scope</c>, e.g. a delegated agent.act token) are refused, so the assistant cannot drive its own relay.
    /// </summary>
    public const string TeacherAssistantUse = "identity.assistant.teacher";
    public const string UsersManage = "identity.users.manage";
}
