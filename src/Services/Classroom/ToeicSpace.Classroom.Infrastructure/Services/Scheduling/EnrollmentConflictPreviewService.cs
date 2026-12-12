using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.DTOs.Scheduling;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;

namespace ToeicSpace.Classroom.Infrastructure.Services.Scheduling;

public sealed class EnrollmentConflictPreviewService(ClassroomDbContext db, IStudentConflictDetector conflicts,
    TimeProvider clock) : IEnrollmentConflictPreviewService
{
    public async Task<StudentConflictPreview> PreviewAsync(Guid classId, IReadOnlyList<Guid> studentIds,
        ConflictDetailsRequest? details, CancellationToken ct)
    {
        if (studentIds is null || studentIds.Count is < 1 or > 1000 || studentIds.Contains(Guid.Empty) ||
            studentIds.Distinct().Count() != studentIds.Count)
            throw new ClassRuleException("invalid_students", "Provide 1 to 1000 distinct student identifiers.");
        var classroom = await db.Classes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == classId &&
            x.Status != ClassStatus.Deleted, ct) ?? throw ClassRuleException.NotFound();
        if (!classroom.CanManageEnrollments()) throw ClassRuleException.InvalidState();
        var students = await db.Students.AsNoTracking().Where(x => studentIds.Contains(x.StudentId)).ToListAsync(ct);
        var eligible = students.Where(x => x.IsEligible && x.Role == "User" &&
            (x.Status == "PendingActivation" || x.Status == "Active" && x.IsVerified))
            .Select(x => x.StudentId).ToArray();
        var enrolled = await db.ClassEnrollments.AsNoTracking().Where(x => x.ClassId == classId &&
            studentIds.Contains(x.StudentId) && x.Status == EnrollmentStatus.Active && x.WithdrawnAt == null)
            .Select(x => x.StudentId).ToListAsync(ct);
        if (studentIds.Count == 1)
        {
            if (students.Count == 0)
                throw new ClassRuleException("student_not_synchronized", "Student data is not synchronized yet. Retry later.", 503);
            if (eligible.Length == 0)
                throw new ClassRuleException("ineligible_student", "Selected account is ineligible for enrollment.");
            if (enrolled.Count > 0)
                throw new ClassRuleException("already_enrolled", "Student is already enrolled in this class.", 409);
        }
        // Bulk enrollment reports invalid rows individually. Preview conflicts for the rows that may succeed.
        var candidates = eligible.Except(enrolled).ToArray();
        var now = clock.GetUtcNow().UtcDateTime;
        var sessions = await db.ClassSessions.AsNoTracking().Where(x => x.ClassId == classId &&
                x.Status != SessionStatus.Cancelled && x.EndAt > now)
            .Select(x => new StudentConflictSession(x.Id, x.ClassId, x.StartAt, x.EndAt)).ToListAsync(ct);
        return await conflicts.PreviewAsync(sessions, candidates, details, ct);
    }
}
