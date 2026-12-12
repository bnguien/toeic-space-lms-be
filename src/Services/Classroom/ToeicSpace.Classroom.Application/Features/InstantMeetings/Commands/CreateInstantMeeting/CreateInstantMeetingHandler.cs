using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.CreateInstantMeeting;

public sealed class CreateInstantMeetingHandler(ClassAccessService access, IInstantMeetingRepository meetings,
    IInstantMeetingProvider provider, TimeProvider clock)
    : IRequestHandler<CreateInstantMeetingCommand, InstantMeetingDto>
{
    public async Task<InstantMeetingDto> Handle(CreateInstantMeetingCommand request, CancellationToken ct)
    {
        var classroom = await access.EnsureStaffAsync(request.ClassId, request.ActorId, false, ct);
        if (classroom.Status != ClassStatus.Active) throw ClassRuleException.InvalidState();
        var meeting = await meetings.ReserveAsync(request.ClassId, request.ActorId, ct);
        if (!meeting.IsActive)
        {
            // Finish the durable reservation even if the browser disconnects.
            try
            {
                await provider.CreateSpaceAsync(meeting, CancellationToken.None);
                classroom = await access.EnsureStaffAsync(request.ClassId, request.ActorId, false, CancellationToken.None);
                if (classroom.Status != ClassStatus.Active) throw ClassRuleException.InvalidState();
            }
            catch
            {
                meeting.EndedAt = clock.GetUtcNow().UtcDateTime;
                await meetings.SaveAsync(CancellationToken.None);
                throw;
            }
            await meetings.SaveAsync(CancellationToken.None);
        }
        return InstantMeetingDto.From(meeting, true);
    }
}
