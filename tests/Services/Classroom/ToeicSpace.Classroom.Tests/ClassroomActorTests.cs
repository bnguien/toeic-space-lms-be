using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Domain.Exceptions;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassroomActorTests
{
    [Theory]
    [InlineData("Admin", true, false, false)]
    [InlineData("Teacher", false, true, false)]
    [InlineData("User", false, false, true)]
    public void Maps_authenticated_claims(string role, bool admin, bool teacher, bool user)
    {
        var id = Guid.NewGuid();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(AccessTokenDefaults.SubjectClaim, id.ToString()), new Claim("role", role)
        ], "Bearer", "sub", "role"));
        var actor = principal.GetClassroomActor();
        Assert.Equal(new ClassroomActor(id, admin, teacher, user), actor);
        Assert.Equal(admin || teacher, actor.IsStaff);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("bad-id", true)]
    [InlineData("00000000-0000-0000-0000-000000000000", true)]
    [InlineData("11111111-1111-4111-8111-111111111111", false)]
    public async Task Both_controllers_reject_invalid_identity_before_dispatch(string? subject, bool authenticated)
    {
        var identity = new ClaimsIdentity(authenticated ? "Bearer" : null);
        if (subject != null) identity.AddClaim(new Claim(AccessTokenDefaults.SubjectClaim, subject));
        var context = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var materials = new ClassroomMaterialsController(null!) { ControllerContext = context };
        var posts = new ClassPostsController(null!) { ControllerContext = context };
        var a = await Assert.ThrowsAsync<ClassRuleException>(() => materials.List(Guid.NewGuid(), null, default));
        var b = await Assert.ThrowsAsync<ClassRuleException>(() => posts.List(Guid.NewGuid(), default));
        Assert.Equal((401, "invalid_subject", "Invalid user identity."), (a.StatusCode, a.Code, a.Message));
        Assert.Equal((a.StatusCode, a.Code, a.Message), (b.StatusCode, b.Code, b.Message));
    }
}
