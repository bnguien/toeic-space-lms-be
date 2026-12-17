using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Classroom.API.Security;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public class FunctionalAuthorizationTests
{
    [Theory]
    [InlineData(AuthorizationPolicies.TeachingSelf, "User", true, false)]
    [InlineData(AuthorizationPolicies.TeachingSelf, "Admin", true, false)]
    [InlineData(AuthorizationPolicies.TeachingSelf, "Teacher", true, true)]
    [InlineData(AuthorizationPolicies.EnrollmentManage, "Admin", true, true)]
    [InlineData(AuthorizationPolicies.EnrollmentManage, "Teacher", true, false)]
    [InlineData(AuthorizationPolicies.MaterialManage, "Teacher", true, true)]
    [InlineData(AuthorizationPolicies.MaterialManage, "User", true, false)]
    [InlineData(AuthorizationPolicies.PostAccess, "Admin", true, true)]
    [InlineData(AuthorizationPolicies.PostAccess, "Teacher", true, true)]
    [InlineData(AuthorizationPolicies.PostAccess, "User", true, true)]
    [InlineData(AuthorizationPolicies.PostAccess, "Student", true, false)]
    [InlineData(AuthorizationPolicies.PostAccess, "User", false, false)]
    [InlineData(AuthorizationPolicies.MessagingAccess, "Teacher", true, true)]
    [InlineData(AuthorizationPolicies.MessagingAccess, "User", true, true)]
    [InlineData(AuthorizationPolicies.MessagingAccess, "Admin", true, false)]
    [InlineData(AuthorizationPolicies.MessagingAccess, "User", false, false)]
    [InlineData(AuthorizationPolicies.MaterialRead, "User", true, true)]
    [InlineData(AuthorizationPolicies.AssignmentReadOwn, "User", true, true)]
    [InlineData(AuthorizationPolicies.AssignmentReadOwn, "Admin", true, false)]
    [InlineData(AuthorizationPolicies.MaterialRead, "Student", true, false)]
    [InlineData(AuthorizationPolicies.MaterialRead, null, true, false)]
    [InlineData(AuthorizationPolicies.MaterialRead, "User", false, false)]
    public async Task Functional_policy_requires_the_existing_role(
        string permission, string? role, bool authenticated, bool expected)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        AuthorizationPolicies.Register(services);
        using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var claims = new List<Claim> { new("permission", permission) };
        if (role is not null)
            claims.Add(new Claim("role", role));
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(claims, authenticated ? "Bearer" : null, "sub", "role"));

        var result = await authorization.AuthorizeAsync(principal, permission);

        Assert.Equal(expected, result.Succeeded);
    }
}
