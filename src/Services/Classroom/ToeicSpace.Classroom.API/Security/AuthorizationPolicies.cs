using Microsoft.AspNetCore.Authorization;

namespace ToeicSpace.Classroom.API.Security;

public static class AuthorizationPolicies
{
    /// <summary>
    /// Can read the analytics endpoints (aggregates over classes and enrollments). The AI analyst calls them with a
    /// short-lived Admin token carrying scope agent.read, which is rejected on anything but GET/HEAD.
    /// </summary>
    public const string AnalyticsReader = "classroom.analytics.read";

    /// <summary>Role names issued by the Identity service (see UserRole).</summary>
    public static readonly string[] AnalyticsReaderRoles = ["Admin"];

    public const string AssignmentManage = "classroom.assignment.manage";
    public const string AssignmentReadOwn = "classroom.assignment.read.own";
    public const string AttendanceAudit = "classroom.attendance.audit";
    public const string AttendanceManage = "classroom.attendance.manage";
    public const string AttendanceReadOwn = "classroom.attendance.read.own";
    public const string ClassAdmin = "classroom.class.admin";
    public const string ClassOperate = "classroom.class.operate";
    public const string EnrollmentManage = "classroom.enrollment.manage";
    public const string FacilitiesManage = "classroom.facilities.manage";
    public const string GradebookMaintain = "classroom.gradebook.maintain";
    public const string GradebookManage = "classroom.gradebook.manage";
    public const string LearningReadOwn = "classroom.learning.read.own";
    public const string MaterialManage = "classroom.material.manage";

    /// <summary>1-to-1 teacher/student messaging. Pair rules are enforced per request by MessagingAccess.</summary>
    public const string MessagingAccess = "classroom.messaging.access";
    public const string PostAccess = "classroom.posts.access";
    public const string MaterialRead = "classroom.material.read";
    public const string ScheduleManage = "classroom.schedule.manage";
    public const string SessionAudit = "classroom.session.audit";
    public const string SessionIntegrationRetry = "classroom.session.integration.retry";
    public const string SessionManage = "classroom.session.manage";
    public const string SessionRead = "classroom.session.read";
    public const string TeachingSelf = "classroom.teaching.self";

    public static void Register(IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthorizationPolicies.AssignmentManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
            .AddPolicy(AuthorizationPolicies.AssignmentReadOwn, policy => policy.RequireAuthenticatedUser().RequireRole("User"))
            .AddPolicy(AuthorizationPolicies.AttendanceAudit, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.AttendanceManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
            .AddPolicy(AuthorizationPolicies.AttendanceReadOwn, policy => policy.RequireAuthenticatedUser().RequireRole("User"))
            .AddPolicy(AuthorizationPolicies.ClassAdmin, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.ClassOperate, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
            .AddPolicy(AuthorizationPolicies.EnrollmentManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.FacilitiesManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.GradebookMaintain, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.GradebookManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
            .AddPolicy(AuthorizationPolicies.LearningReadOwn, policy => policy.RequireAuthenticatedUser().RequireRole("User"))
            .AddPolicy(AuthorizationPolicies.MaterialManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
            .AddPolicy(AuthorizationPolicies.MessagingAccess, policy => policy.RequireAuthenticatedUser().RequireRole("Teacher", "User"))
            .AddPolicy(AuthorizationPolicies.PostAccess, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher", "User"))
            .AddPolicy(AuthorizationPolicies.MaterialRead, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher", "User"))
            .AddPolicy(AuthorizationPolicies.ScheduleManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.SessionAudit, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.SessionIntegrationRetry, policy => policy.RequireAuthenticatedUser().RequireRole("Admin"))
            .AddPolicy(AuthorizationPolicies.SessionManage, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher"))
            .AddPolicy(AuthorizationPolicies.SessionRead, policy => policy.RequireAuthenticatedUser().RequireRole("Admin", "Teacher", "User"))
            .AddPolicy(AuthorizationPolicies.TeachingSelf, policy => policy.RequireAuthenticatedUser().RequireRole("Teacher"))
            .AddPolicy(AuthorizationPolicies.AnalyticsReader, p => p
                .RequireAuthenticatedUser()
                .RequireRole(AuthorizationPolicies.AnalyticsReaderRoles));
    }
}
