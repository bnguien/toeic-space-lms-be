using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Persistence;

public sealed partial class ClassroomDbContext
{
    public bool SuppressActivityEvents { get; set; }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        if (SuppressActivityEvents)
            return await base.SaveChangesAsync(ct);

        var events = await CaptureActivitiesAsync(ct);
        foreach (var message in events)
            LmsOutboxMessage.Add(this, message);
        try
        {
            return await base.SaveChangesAsync(ct);
        }
        catch
        {
            var ids = events.Select(x => x.Id).ToHashSet();
            foreach (var pending in ChangeTracker.Entries<LmsOutboxMessage>().Where(x => ids.Contains(x.Entity.Id)).ToArray())
                pending.State = EntityState.Detached;
            throw;
        }
    }

    private async Task<List<LmsActivityIntegrationEvent>> CaptureActivitiesAsync(CancellationToken ct)
    {
        var events = new List<LmsActivityIntegrationEvent>();
        var audience = new Dictionary<Guid, Guid[]>();
        var names = new Dictionary<Guid, string>();
        async Task Add(LmsActivity type, Guid classId, Guid relatedId, Guid[]? recipients = null,
            Guid? sessionTeacher = null, bool includeClassTeacher = true, string? extraDetail = null, string? navigationPath = null)
        {
            if (recipients == null)
            {
                if (!audience.TryGetValue(classId, out var students))
                {
                    students = await ClassEnrollments.Where(x => x.ClassId == classId &&
                        x.Status == EnrollmentStatus.Active && x.WithdrawnAt == null).Select(x => x.StudentId).ToArrayAsync(ct);
                    audience.Add(classId, students);
                }
                var teacher = sessionTeacher;
                if (!teacher.HasValue && includeClassTeacher)
                    teacher = await ClassInstructors.Where(x => x.ClassId == classId && x.UnassignedAt == null)
                        .Select(x => (Guid?)x.TeacherId).FirstOrDefaultAsync(ct);
                recipients = teacher is { } id ? students.Append(id).Distinct().ToArray() : students;
            }
            if (recipients.Length == 0) return;
            if (!names.TryGetValue(classId, out var name))
            {
                name = Classes.Local.FirstOrDefault(x => x.Id == classId)?.Name ??
                    await Classes.Where(x => x.Id == classId).Select(x => x.Name).FirstAsync(ct);
                names.Add(classId, name);
            }
            var detail = string.IsNullOrWhiteSpace(extraDetail) ? $"Lớp: {name}." : $"Lớp: {name}. {extraDetail}";
            events.Add(new(type, recipients, relatedId, detail) { NavigationPath = navigationPath });
        }

        foreach (var entry in ChangeTracker.Entries().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray())
        {
            if (entry.State == EntityState.Deleted)
            {
                if (entry.Entity is GradebookPublication removed)
                    await Add(LmsActivity.GradeUnpublished, removed.ClassId, removed.ClassId, includeClassTeacher: false,
                        extraDetail: string.IsNullOrWhiteSpace(removed.AssignmentTitle) ? null : $"Bài tập: {removed.AssignmentTitle}.");
                continue;
            }
            var added = entry.State == EntityState.Added;
            bool Changed(string field) => !added && entry.Property(field).IsModified &&
                !Equals(entry.Property(field).OriginalValue, entry.Property(field).CurrentValue);
            switch (entry.Entity)
            {
                case InstantMeeting room when room.MeetingUrl != null &&
                    (room.IsActive ? Changed(nameof(room.MeetingUrl)) :
                        Changed(nameof(room.EndedAt)) && !Changed(nameof(room.MeetingUrl))):
                    await Add(room.IsActive ? LmsActivity.InstantMeetingStarted : LmsActivity.InstantMeetingEnded,
                        room.ClassId, room.Id, includeClassTeacher: false,
                        navigationPath: $"/my-classes/{room.ClassId:D}?tab=learn&meetingId={room.Id:D}");
                    break;
                case ClassEnrollment e when added && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null:
                    await Add(LmsActivity.StudentEnrolled, e.ClassId, e.ClassId, [e.StudentId]);
                    break;
                case ClassEnrollment e when Changed(nameof(e.Status)) && e.Status == EnrollmentStatus.Withdrawn:
                    await Add(LmsActivity.StudentWithdrawn, e.ClassId, e.ClassId, [e.StudentId]);
                    break;
                case ClassInstructor i when added && i.UnassignedAt == null:
                    await Add(LmsActivity.TeacherAssigned, i.ClassId, i.ClassId, [i.TeacherId]);
                    await Add(LmsActivity.ClassTeacherChanged, i.ClassId, i.ClassId, includeClassTeacher: false);
                    break;
                case ClassInstructor i when Changed(nameof(i.UnassignedAt)) && i.UnassignedAt.HasValue:
                    await Add(LmsActivity.TeacherUnassigned, i.ClassId, i.ClassId, [i.TeacherId]);
                    break;
                case Class c when Changed(nameof(c.Status)):
                    if (c.Status == ClassStatus.Active && Equals(entry.Property(nameof(c.Status)).OriginalValue, ClassStatus.Draft))
                        await Add(LmsActivity.ClassStarted, c.Id, c.Id);
                    if (c.Status == ClassStatus.Completed && Equals(entry.Property(nameof(c.Status)).OriginalValue, ClassStatus.Active))
                        await Add(LmsActivity.ClassCompleted, c.Id, c.Id);
                    // Students only: the teacher is the one pausing or resuming.
                    if (c.Status == ClassStatus.Paused)
                        await Add(LmsActivity.ClassPaused, c.Id, c.Id, includeClassTeacher: false);
                    if (c.Status == ClassStatus.Active && Equals(entry.Property(nameof(c.Status)).OriginalValue, ClassStatus.Paused))
                        await Add(LmsActivity.ClassResumed, c.Id, c.Id, includeClassTeacher: false);
                    break;
                case Class c when Changed(nameof(c.Name)) || Changed(nameof(c.StartDate)) ||
                    Changed(nameof(c.EndDate)) || Changed(nameof(c.DefaultRoomId)):
                    await Add(LmsActivity.ClassUpdated, c.Id, c.Id);
                    break;
                case ClassSchedule schedule when added:
                    await Add(LmsActivity.ScheduleCreated, schedule.ClassId, schedule.Id, sessionTeacher: schedule.TeacherId);
                    break;
                case ClassSession session:
                    LmsActivity? activity = null;
                    if (added && session.ClassScheduleId == null) activity = LmsActivity.SessionAdded;
                    else if (Changed(nameof(session.Status)) && session.Status == SessionStatus.Cancelled) activity = LmsActivity.SessionCancelled;
                    else if (Changed(nameof(session.StartAt)) || Changed(nameof(session.EndAt)) || Changed(nameof(session.RoomId)))
                        activity = LmsActivity.SessionUpdated;
                    if (activity.HasValue)
                        await Add(activity.Value, session.ClassId, session.Id, sessionTeacher: session.TeacherId);
                    break;
                case AttendanceAudit audit when audit.PreviousStatus != audit.NewStatus:
                    if (audit.PreviousStatus != null || audit.NewStatus == AttendanceStatus.Absent)
                        events.Add(new(audit.PreviousStatus == null ? LmsActivity.AttendanceAbsent : LmsActivity.AttendanceAdjusted,
                            [audit.StudentId], audit.ClassSessionId, ""));
                    break;
                case AssignmentSubmission submission when added:
                    var submittedAssignment = await ClassAssignments.AsNoTracking()
                        .Where(x => x.Id == submission.AssignmentId)
                        .Select(x => new { x.ClassId, x.Title }).SingleAsync(ct);
                    var instructors = await ClassInstructors.AsNoTracking()
                        .Where(x => x.ClassId == submittedAssignment.ClassId && x.UnassignedAt == null)
                        .Select(x => x.TeacherId).Distinct().ToArrayAsync(ct);
                    await Add(LmsActivity.AssignmentFilesSubmitted, submittedAssignment.ClassId,
                        submittedAssignment.ClassId, instructors, extraDetail: $"Bài tập: {submittedAssignment.Title}.");
                    break;
                case ClassAssignment assignment when assignment.Status == AssignmentStatus.Published &&
                    (added || Changed(nameof(assignment.Status))):
                    // Related id is the class: the notice opens the class workspace on its assignments tab.
                    await Add(LmsActivity.AssignmentPublished, assignment.ClassId, assignment.ClassId,
                        includeClassTeacher: false);
                    break;
                case SessionMeetProvisioning meet when Changed(nameof(meet.MeetingUrl)) || (added && meet.MeetingUrl != null):
                    var lesson = await ClassSessions.AsNoTracking().SingleAsync(x => x.Id == meet.ClassSessionId, ct);
                    await Add(LmsActivity.MeetChanged, lesson.ClassId, lesson.Id, sessionTeacher: lesson.TeacherId);
                    break;
                case GradebookPublication pub when added:
                    var fileAssignment = await ClassAssignments.AsNoTracking()
                        .AnyAsync(a => a.Id == pub.AssignmentId && a.ClassId == pub.ClassId && a.Kind == AssignmentKind.FileAssignment, ct);
                    Guid[]? gradedRecipients = fileAssignment ? await (
                        from result in AssignmentStudentResults.AsNoTracking()
                        join submission in AssignmentSubmissions.AsNoTracking()
                            on result.EffectiveSubmissionId equals (Guid?)submission.Id
                        join enrollment in ClassEnrollments.AsNoTracking() on result.StudentId equals enrollment.StudentId
                        where result.AssignmentId == pub.AssignmentId && submission.AssignmentId == result.AssignmentId &&
                            submission.StudentId == result.StudentId && submission.Score != null &&
                            enrollment.ClassId == pub.ClassId && enrollment.Status == EnrollmentStatus.Active && enrollment.WithdrawnAt == null
                        select result.StudentId).Distinct().ToArrayAsync(ct) : null;
                    await Add(LmsActivity.GradePublished, pub.ClassId, pub.ClassId, gradedRecipients, includeClassTeacher: false,
                        extraDetail: string.IsNullOrWhiteSpace(pub.AssignmentTitle) ? null : $"Bài tập: {pub.AssignmentTitle}.",
                        navigationPath: $"/my-classes/{pub.ClassId:D}?assignmentId={pub.AssignmentId:D}");
                    break;
                case AssignmentStudentResult result when result.Feedback is not null &&
                    (added || entry.Property(nameof(result.Feedback)).OriginalValue == null):
                    var feedbackAssignment = await ClassAssignments.AsNoTracking().SingleAsync(a => a.Id == result.AssignmentId, ct);
                    if (feedbackAssignment.Kind == AssignmentKind.PracticeSet && feedbackAssignment.Status == AssignmentStatus.Published &&
                        await ClassEnrollments.AsNoTracking().AnyAsync(e => e.ClassId == feedbackAssignment.ClassId &&
                            e.StudentId == result.StudentId && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null, ct))
                        await Add(LmsActivity.AssignmentFeedbackPublished, feedbackAssignment.ClassId, feedbackAssignment.ClassId,
                            [result.StudentId], navigationPath: $"/my-classes/{feedbackAssignment.ClassId:D}?assignmentId={result.AssignmentId:D}");
                    break;
                case ClassroomMaterial material when added && material.Status == "Published":
                    await AddMaterialNotice(material);
                    break;
                case ClassroomMaterial material when Changed(nameof(material.Status)) && material.Status == "Published":
                    await AddMaterialNotice(material);
                    break;
            }
        }
        async Task AddMaterialNotice(ClassroomMaterial material)
        {
            var students = await ClassEnrollments.Where(x => x.ClassId == material.ClassId &&
                x.Status == EnrollmentStatus.Active && x.WithdrawnAt == null).Select(x => x.StudentId).ToArrayAsync(ct);
            var className = Classes.Local.FirstOrDefault(x => x.Id == material.ClassId)?.Name ??
                await Classes.Where(x => x.Id == material.ClassId).Select(x => x.Name).FirstAsync(ct);
            var detail = $"Lớp: {className}. Học liệu: {material.Title}";
            if (students.Length > 0)
                events.Add(new(LmsActivity.ClassroomMaterialAdded, students, material.Id, detail));
            var teachers = await ClassInstructors.Where(x => x.ClassId == material.ClassId && x.UnassignedAt == null)
                .Select(x => x.TeacherId).Distinct().ToArrayAsync(ct);
            if (teachers.Length > 0)
                events.Add(new(LmsActivity.ClassroomMaterialPublished, teachers, material.Id, detail));
        }
        return events;
    }
}
