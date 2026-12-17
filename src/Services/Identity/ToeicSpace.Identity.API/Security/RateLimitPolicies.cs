namespace ToeicSpace.Identity.API.Security;

public static class RateLimitPolicies
{
    /// <summary>
    /// Endpoints that accept credentials or OTPs: 5 requests per minute per client IP and endpoint.
    /// </summary>
    public const string Credentials = "auth";

    /// <summary>
    /// Session maintenance (refresh, sign-out, profile): 30 requests per minute per client IP.
    /// </summary>
    public const string Session = "session";

    /// <summary>
    /// The admin "Ask AI" panel (questions + polling): 120 requests per minute per signed-in user.
    /// </summary>
    public const string Assistant = "assistant";

    /// <summary>
    /// The teacher assistant widget (messages, task polling, approvals): 90 requests per minute per signed-in teacher.
    /// </summary>
    public const string TeacherAssistant = "assistant-teacher";

    public const int TeacherAssistantPermitsPerMinute = 90;

    /// <summary>
    /// The assistant's token exchange (POST api/v1/agent/token), per client IP. SeasonedAgents mints one delegated
    /// token per active teacher every few minutes (they live at most 5 minutes) from a single host, so the 5/min
    /// credentials limit capped it at five teachers a minute. The agent key is a 256-bit secret checked in constant
    /// time, so a higher limit does not make guessing it practical.
    /// </summary>
    public const string AgentToken = "agent-token";

    public const int AgentTokenPermitsPerMinute = 300;
}
