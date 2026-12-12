using System.Security.Claims;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Security;

public static class ClassroomActorExtensions
{
    public static ClassroomActor GetClassroomActor(this ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(user.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id) ||
            id == Guid.Empty)
            throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);

        return new(id, user.IsInRole("Admin"), user.IsInRole("Teacher"), user.IsInRole("User"));
    }
}
