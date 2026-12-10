using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class GradebookDataReader(ClassroomDbContext db, TimeProvider clock) : IGradebookDataReader
{
    private async Task<Dictionary<Guid, string>> TeacherNamesAsync(IReadOnlyCollection<Guid> classIds, CancellationToken ct) =>
        (await (from i in db.ClassInstructors.AsNoTracking()
                join t in db.Teachers.AsNoTracking() on i.TeacherId equals t.TeacherId
                where classIds.Contains(i.ClassId) && i.UnassignedAt == null
                orderby i.AssignedAt
                select new { i.ClassId, t.Name }).ToListAsync(ct))
        .GroupBy(x => x.ClassId).ToDictionary(g => g.Key, g => g.Last().Name);

    public async Task<GradebookClassInfo?> GetClassAsync(Guid classId, CancellationToken ct)
    {
        var c = await db.Classes.AsNoTracking().Where(x => x.Id == classId)
            .Select(x => new { x.Id, x.Code, x.Name, x.Status, x.StartDate, x.EndDate }).SingleOrDefaultAsync(ct);
        if (c is null) return null;
        var names = await TeacherNamesAsync([classId], ct);
        return new(c.Id, c.Code, c.Name, c.Status, c.StartDate, c.EndDate, names.GetValueOrDefault(classId));
    }

    public async Task<IReadOnlyList<GradebookClassInfo>> ListClassesAsync(
        string? search, ClassStatus? status, int limit, CancellationToken ct)
    {
        var query = db.Classes.AsNoTracking().Where(x => x.Status != ClassStatus.Deleted);
        if (status is { } s) query = query.Where(x => x.Status == s);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }

        var classes = await query.OrderBy(x => x.Name).Take(limit)
            .Select(x => new { x.Id, x.Code, x.Name, x.Status, x.StartDate, x.EndDate }).ToListAsync(ct);
        var names = await TeacherNamesAsync([.. classes.Select(c => c.Id)], ct);
        return [.. classes.Select(c => new GradebookClassInfo(c.Id, c.Code, c.Name, c.Status, c.StartDate, c.EndDate,
            names.GetValueOrDefault(c.Id)))];
    }

    public Task<bool> IsCurrentInstructorAsync(Guid classId, Guid teacherId, CancellationToken ct) =>
        db.ClassInstructors.AsNoTracking()
            .AnyAsync(x => x.ClassId == classId && x.TeacherId == teacherId && x.UnassignedAt == null, ct);

    public Task<bool> HasEnrollmentAsync(Guid classId, Guid studentId, CancellationToken ct) =>
        db.ClassEnrollments.AsNoTracking().AnyAsync(x => x.ClassId == classId && x.StudentId == studentId, ct);

    public async Task<IReadOnlyList<GradebookStudent>> GetRosterAsync(Guid classId, CancellationToken ct) =>
        await (from e in db.ClassEnrollments.AsNoTracking()
               join s in db.Students.AsNoTracking() on e.StudentId equals s.StudentId
               where e.ClassId == classId && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null
               orderby s.Name
               select new GradebookStudent(s.StudentId, s.Name, s.Email, e.EnrolledAt)).ToListAsync(ct);

    public async Task<GradebookStudent?> GetStudentAsync(Guid classId, Guid studentId, CancellationToken ct) =>
        await (from e in db.ClassEnrollments.AsNoTracking()
               join s in db.Students.AsNoTracking() on e.StudentId equals s.StudentId
               where e.ClassId == classId && e.StudentId == studentId
               orderby e.EnrolledAt descending
               select new GradebookStudent(s.StudentId, s.Name, s.Email, e.EnrolledAt)).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, AttendanceCounts>> GetAttendanceAsync(Guid classId, CancellationToken ct)
    {
        var grouped = await (from r in db.Set<AttendanceRecord>().AsNoTracking()
                             join s in db.ClassSessions.AsNoTracking() on r.ClassSessionId equals s.Id
                             where s.ClassId == classId && s.Status != SessionStatus.Cancelled
                             group r by new { r.StudentId, r.Status }
                             into g
                             select new { g.Key.StudentId, g.Key.Status, Count = g.Count() }).ToListAsync(ct);
        return grouped.GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g => new AttendanceCounts(
            g.Where(x => x.Status == AttendanceStatus.Present).Sum(x => x.Count),
            g.Where(x => x.Status == AttendanceStatus.Late).Sum(x => x.Count),
            g.Where(x => x.Status == AttendanceStatus.Absent).Sum(x => x.Count),
            g.Where(x => x.Status == AttendanceStatus.Excused).Sum(x => x.Count)));
    }

    public async Task<IReadOnlyList<AttendanceEntry>> GetAttendanceHistoryAsync(
        Guid classId, Guid studentId, CancellationToken ct) =>
        await (from r in db.Set<AttendanceRecord>().AsNoTracking()
               join s in db.ClassSessions.AsNoTracking() on r.ClassSessionId equals s.Id
               where s.ClassId == classId && r.StudentId == studentId && s.Status != SessionStatus.Cancelled
               orderby s.StartAt descending
               select new AttendanceEntry(s.Id, s.Title, s.StartAt, r.Status, r.Note)).ToListAsync(ct);

    public async Task<IReadOnlySet<Guid>> GetPublishedAssignmentIdsAsync(Guid classId, CancellationToken ct) =>
        (await db.GradebookPublications.AsNoTracking().Where(x => x.ClassId == classId)
            .Select(x => x.AssignmentId).ToListAsync(ct)).ToHashSet();

    public async Task SetPublicationAsync(
        Guid classId, Guid assignmentId, string assignmentTitle, Guid actorId, bool published, CancellationToken ct)
    {
        var existing = await db.GradebookPublications
            .SingleOrDefaultAsync(x => x.ClassId == classId && x.AssignmentId == assignmentId, ct);
        if (published && existing is null)
            db.GradebookPublications.Add(new()
            {
                ClassId = classId,
                AssignmentId = assignmentId,
                PublishedBy = actorId,
                PublishedAt = clock.GetUtcNow().UtcDateTime,
                AssignmentTitle = assignmentTitle
            });
        else if (!published && existing is not null)
        {
            existing.AssignmentTitle = assignmentTitle;
            db.GradebookPublications.Remove(existing);
        }
        else
            return;
        await db.SaveChangesAsync(ct);
    }
}
