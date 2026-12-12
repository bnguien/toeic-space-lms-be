using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.EndInstantMeeting;

public sealed class EndInstantMeetingHandler(ClassAccessService access, IInstantMeetingRepository meetings,
    IInstantMeetingProvider provider, TimeProvider clock)
    : IRequestHandler<EndInstantMeetingCommand, InstantMeetingDto>
{
    public async Task<InstantMeetingDto> Handle(EndInstantMeetingCommand request, CancellationToken ct)
    {
        await access.EnsureStaffAsync(request.ClassId, request.ActorId, false, ct);
        var meeting = await meetings.FindAsync(request.ClassId, request.MeetingId, ct);
        if (meeting.IsActive)
        {
            meeting.EndedAt = clock.GetUtcNow().UtcDateTime;
            if (!await meetings.SaveAsync(ct)) return InstantMeetingDto.From(meeting, false);
            if (await provider.EndConferenceAsync(meeting, CancellationToken.None))
            {
                meeting.ConferenceEndConfirmed = true;
                await meetings.SaveAsync(CancellationToken.None);
            }
        }
        return InstantMeetingDto.From(meeting, false);
    }
}
