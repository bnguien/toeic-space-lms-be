using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.DTOs.TeacherStats;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

/// <summary>Read-only aggregates for the teacher workspace; all figures come from the Classroom database.</summary>
public sealed class TeacherStatsReader(ClassroomDbContext db) : ITeacherStatsReader
{
    private sealed record SessionRow(Guid Id, Guid ClassId, DateTime StartAt, DateTime EndAt, SessionStatus Status);

    public Task<IReadOnlyList<Guid>> GetCurrentClassIdsAsync(Guid teacherId, CancellationToken ct) =>
        PersistenceExceptionTranslator.ExecuteAsync<IReadOnlyList<Guid>>(async () => await db.ClassInstructors
            .AsNoTracking()
            .Where(i => i.TeacherId == teacherId && i.UnassignedAt == null
                && i.Class.Status != ClassStatus.Archived && i.Class.Status != ClassStatus.Deleted)
            .Select(i => i.ClassId).Distinct().ToListAsync(ct));

    public Task<TeachingStatsDto> GetStatsAsync(IReadOnlyCollection<Guid> classIds, DateTime? from, DateTime? to,
        DateTime now, CancellationToken ct) =>
        PersistenceExceptionTranslator.ExecuteAsync(async () =>
        {
            var ids = classIds.ToArray();
            var sessionQuery = db.ClassSessions.AsNoTracking().Where(s => ids.Contains(s.ClassId));
            if (from is { } f) sessionQuery = sessionQuery.Where(s => s.StartAt >= f);
            if (to is { } t) sessionQuery = sessionQuery.Where(s => s.StartAt < t);
            var sessions = await sessionQuery
                .Select(s => new SessionRow(s.Id, s.ClassId, s.StartAt, s.EndAt, s.Status)).ToListAsync(ct);
            var taught = sessions.Where(s => IsTaught(s, now)).ToArray();

            var sessionIds = sessions.Select(s => s.Id).ToArray();
            var attendance = await db.Set<Domain.Entities.AttendanceRecord>().AsNoTracking()
                .Where(a => sessionIds.Contains(a.ClassSessionId))
                .GroupBy(a => a.Status).Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

            var students = await db.ClassEnrollments.AsNoTracking()
                .Where(e => ids.Contains(e.ClassId) && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null)
                .Select(e => e.StudentId).Distinct().CountAsync(ct);

            var published = db.ClassAssignments.AsNoTracking()
                .Where(a => ids.Contains(a.ClassId) && a.Status == AssignmentStatus.Published);
            var given = published;
            var due = published.Where(a => a.DueAt != null);
            if (from is { } gf) { given = given.Where(a => a.AvailableFrom >= gf); due = due.Where(a => a.DueAt >= gf); }
            if (to is { } gt) { given = given.Where(a => a.AvailableFrom < gt); due = due.Where(a => a.DueAt < gt); }

            return new TeachingStatsDto(
                from, to, ids.Length, students,
                new SessionCountsDto(
                    sessions.Count(s => s.Status != SessionStatus.Cancelled),
                    taught.Length,
                    sessions.Count(s => s.Status == SessionStatus.Scheduled && s.StartAt > now),
                    sessions.Count(s => s.Status == SessionStatus.Cancelled)),
                (int)Math.Round(taught.Sum(s => (s.EndAt - s.StartAt).TotalMinutes)),
                new AttendanceCountsDto(
                    attendance.GetValueOrDefault(AttendanceStatus.Present),
                    attendance.GetValueOrDefault(AttendanceStatus.Late),
                    attendance.GetValueOrDefault(AttendanceStatus.Absent),
                    attendance.GetValueOrDefault(AttendanceStatus.Excused)),
                new AssignmentCountsDto(await given.CountAsync(ct), await due.CountAsync(ct)));
        });

    public Task<IReadOnlyList<TeacherClassSummaryDto>> GetClassSummariesAsync(IReadOnlyCollection<Guid> classIds,
        DateTime now, CancellationToken ct) =>
        PersistenceExceptionTranslator.ExecuteAsync<IReadOnlyList<TeacherClassSummaryDto>>(async () =>
        {
            var ids = classIds.ToArray();
            var classes = await db.Classes.AsNoTracking().Where(c => ids.Contains(c.Id))
                .Select(c => new { c.Id, c.Code, c.Name, c.Description, c.Status, c.StartDate, c.EndDate })
                .ToListAsync(ct);
            var students = await db.ClassEnrollments.AsNoTracking()
                .Where(e => ids.Contains(e.ClassId) && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null)
                .GroupBy(e => e.ClassId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
            var sessions = (await db.ClassSessions.AsNoTracking()
                    .Where(s => ids.Contains(s.ClassId) && s.Status != SessionStatus.Cancelled)
                    .Select(s => new SessionRow(s.Id, s.ClassId, s.StartAt, s.EndAt, s.Status)).ToListAsync(ct))
                .ToLookup(s => s.ClassId);
            var assignments = (await db.ClassAssignments.AsNoTracking()
                    .Where(a => ids.Contains(a.ClassId) && a.Status == AssignmentStatus.Published)
                    .Select(a => new { a.ClassId, a.AvailableFrom, a.DueAt }).ToListAsync(ct))
                .ToLookup(a => a.ClassId);

            return classes
                .Select(c =>
                {
                    var list = sessions[c.Id].ToArray();
                    var next = list.Where(s => s.Status == SessionStatus.Scheduled && s.StartAt > now)
                        .Select(s => (DateTime?)s.StartAt).Min();
                    var given = assignments[c.Id].ToArray();
                    return new TeacherClassSummaryDto(
                        c.Id, c.Code, c.Name, c.Description, c.Status, c.StartDate, c.EndDate,
                        students.GetValueOrDefault(c.Id), list.Length, list.Count(s => IsTaught(s, now)),
                        next is { } n ? DateTime.SpecifyKind(n, DateTimeKind.Utc) : null,
                        given.Length,
                        given.Count(a => a.AvailableFrom <= now && (a.DueAt == null || a.DueAt > now)));
                })
                .OrderBy(c => c.Status == ClassStatus.Active ? 0 : c.Status == ClassStatus.Draft ? 1 : 2)
                .ThenBy(c => c.NextSessionAt ?? DateTime.MaxValue).ThenBy(c => c.Name)
                .ToArray();
        });

    private static bool IsTaught(SessionRow s, DateTime now) =>
        s.Status == SessionStatus.Completed || (s.Status == SessionStatus.Scheduled && s.EndAt <= now);
}
