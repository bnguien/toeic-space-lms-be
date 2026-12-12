using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IInstantMeetingRepository
{
    Task<InstantMeeting?> ActiveAsync(Guid classId, CancellationToken ct);
    Task<InstantMeeting> ReserveAsync(Guid classId, Guid teacherId, CancellationToken ct);
    Task<InstantMeeting> FindAsync(Guid classId, Guid meetingId, CancellationToken ct);
    Task<bool> SaveAsync(CancellationToken ct);
}
