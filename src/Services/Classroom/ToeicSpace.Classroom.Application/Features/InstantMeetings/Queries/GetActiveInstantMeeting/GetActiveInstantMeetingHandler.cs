using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Queries.GetActiveInstantMeeting;

public sealed class GetActiveInstantMeetingHandler(ClassAccessService access, IInstantMeetingRepository meetings)
    : IRequestHandler<GetActiveInstantMeetingQuery, InstantMeetingDto?>
{
    public async Task<InstantMeetingDto?> Handle(GetActiveInstantMeetingQuery request, CancellationToken ct)
    {
        if (request.Role == "User")
            await access.EnsureStudentAsync(request.ClassId, request.ActorId, ct);
        else
            await access.EnsureStaffAsync(request.ClassId, request.ActorId, request.Role == "Admin", ct);
        var meeting = await meetings.ActiveAsync(request.ClassId, ct);
        return meeting is null ? null : InstantMeetingDto.From(meeting, request.Role == "Teacher");
    }
}
