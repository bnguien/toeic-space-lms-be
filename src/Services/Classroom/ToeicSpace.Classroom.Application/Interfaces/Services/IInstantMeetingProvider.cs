using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

public interface IInstantMeetingProvider
{
    Task CreateSpaceAsync(InstantMeeting meeting, CancellationToken ct);
    Task<bool> EndConferenceAsync(InstantMeeting meeting, CancellationToken ct);
}
