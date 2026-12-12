using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class InstantMeetingRepository(ClassroomDbContext db, TimeProvider clock) : IInstantMeetingRepository
{
    public Task<InstantMeeting?> ActiveAsync(Guid classId, CancellationToken ct) =>
        db.InstantMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.ClassId == classId &&
            x.EndedAt == null && x.MeetingUrl != null &&
            db.Classes.Any(c => c.Id == classId && c.Status == ClassStatus.Active) &&
            db.ClassInstructors.Any(i => i.ClassId == classId && i.TeacherId == x.TeacherId && i.UnassignedAt == null) &&
            db.Teachers.Any(t => t.TeacherId == x.TeacherId && t.IsEligible) &&
            db.TeacherGoogleConnections.Any(c => c.TeacherId == x.TeacherId && c.ConnectionId == x.ConnectionId &&
                c.RevokedAt == null), ct);

    public async Task<InstantMeeting> ReserveAsync(Guid classId, Guid teacherId, CancellationToken ct)
    {
        if (!await db.Teachers.AnyAsync(x => x.TeacherId == teacherId && x.IsEligible, ct))
            throw new ClassRuleException("teacher_not_eligible", "Active teacher required.", 403);
        var connectionId = await db.TeacherGoogleConnections.Where(x => x.TeacherId == teacherId &&
            x.RevokedAt == null && x.EncryptedRefreshToken != "").Select(x => (Guid?)x.ConnectionId)
            .SingleOrDefaultAsync(ct) ?? throw new ClassRuleException("google_connection_required", "Connect Google Meet.", 409);
        var existing = await ActiveAsync(classId, ct);
        if (existing != null) return existing;
        var meeting = new InstantMeeting
        {
            ClassId = classId, TeacherId = teacherId, ConnectionId = connectionId,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.InstantMeetings.Add(meeting);
        try
        {
            await db.SaveChangesAsync(ct);
            return meeting;
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            db.Entry(meeting).State = EntityState.Detached;
            return await ActiveAsync(classId, ct) ??
                throw new ClassRuleException("meeting_pending", "Meeting is being prepared. Refresh shortly.", 409);
        }
    }

    public async Task<InstantMeeting> FindAsync(Guid classId, Guid meetingId, CancellationToken ct) =>
        await db.InstantMeetings.SingleOrDefaultAsync(x => x.ClassId == classId && x.Id == meetingId &&
            x.MeetingUrl != null, ct) ?? throw new ClassRuleException("meeting_not_found", "Meeting not found.", 404);

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Count == 1 &&
            ex.Entries[0].Entity is InstantMeeting { EndedAt: not null })
        {
            // Another end or reconciliation won. Its outbox event is authoritative.
            await ex.Entries[0].ReloadAsync(ct);
            if (ex.Entries[0].Entity is not InstantMeeting { EndedAt: not null }) throw;
            return false;
        }
    }
}
