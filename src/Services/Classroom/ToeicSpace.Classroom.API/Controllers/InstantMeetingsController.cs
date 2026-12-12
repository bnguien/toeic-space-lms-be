using ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.CreateInstantMeeting;
using ToeicSpace.Classroom.Application.Features.InstantMeetings.Queries.GetActiveInstantMeeting;
using ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.EndInstantMeeting;

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

[ApiController]
[Route("api/v1/classes/{classId:guid}/meetings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InstantMeetingsController(ISender sender) : ControllerBase
{
    private Guid ActorId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw new ClassRuleException("invalid_subject", "Invalid identity.", 401);

    [HttpPost("instant"), Authorize(Policy = AuthorizationPolicies.TeachingSelf)]
    public Task<InstantMeetingDto> Create(Guid classId, CancellationToken ct) =>
        sender.Send(new CreateInstantMeetingCommand(classId, ActorId), ct);

    [HttpGet("instant/active"), Authorize(Policy = AuthorizationPolicies.SessionRead)]
    public async Task<IActionResult> Active(Guid classId, CancellationToken ct)
    {
        var role = User.IsInRole("Teacher") ? "Teacher" : User.IsInRole("Admin") ? "Admin" : "User";
        var meeting = await sender.Send(new GetActiveInstantMeetingQuery(classId, ActorId, role), ct);
        return meeting is null ? NoContent() : Ok(meeting);
    }

    [HttpPost("{meetingId:guid}/end"), Authorize(Policy = AuthorizationPolicies.TeachingSelf)]
    public Task<InstantMeetingDto> End(Guid classId, Guid meetingId, CancellationToken ct) =>
        sender.Send(new EndInstantMeetingCommand(classId, ActorId, meetingId), ct);
}
