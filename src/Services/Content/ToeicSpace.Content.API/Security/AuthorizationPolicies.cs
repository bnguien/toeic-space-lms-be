namespace ToeicSpace.Content.API.Security;

public static class AuthorizationPolicies
{
    /// <summary>
    /// Can read the analytics endpoints (aggregates over learner activity). The AI analyst calls them with a
    /// short-lived Admin token carrying scope agent.read, which is rejected on anything but GET/HEAD.
    /// </summary>
    public const string AnalyticsReader = "content.analytics.read";

    /// <summary>Role names issued by the Identity service.</summary>
    public static readonly string[] AnalyticsReaderRoles = ["Admin"];

    public const string ContentManage = "content.content.manage";
    public const string LearningUse = "content.learning.use";
}
