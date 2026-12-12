using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class AssignmentWorkRepository(ClassroomDbContext db) : IAssignmentWorkRepository
{
    private DbSet<AssignmentFile> Files => db.Set<AssignmentFile>();
    private DbSet<AssignmentSubmission> Submissions => db.Set<AssignmentSubmission>();

    public async Task<IReadOnlyList<AssignmentFile>> ListInstructionFilesAsync(Guid assignmentId, CancellationToken ct) =>
        await Files.AsNoTracking().Where(x => x.AssignmentId == assignmentId && x.IsInstruction && !x.Removed)
            .OrderBy(x => x.UploadedAt).ThenBy(x => x.Id).ToListAsync(ct);

    public Task<AssignmentFile?> FindFileAsync(Guid assignmentId, Guid fileId, bool tracking, CancellationToken ct) =>
        (tracking ? Files : Files.AsNoTracking()).SingleOrDefaultAsync(x =>
            x.AssignmentId == assignmentId && x.Id == fileId && !x.Removed, ct);

    public async Task<IReadOnlyList<AssignmentFile>> FindPendingFilesAsync(Guid assignmentId, Guid studentId,
        Guid[] fileIds, CancellationToken ct) =>
        await Files.Where(x => x.AssignmentId == assignmentId && x.UploadedBy == studentId &&
            !x.IsInstruction && x.SubmissionId == null && !x.Removed && fileIds.Contains(x.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<AssignmentFile>> ListPendingFilesAsync(Guid assignmentId, Guid studentId, CancellationToken ct) =>
        await Files.AsNoTracking().Where(x => x.AssignmentId == assignmentId && x.UploadedBy == studentId &&
            !x.IsInstruction && x.SubmissionId == null && !x.Removed).OrderBy(x => x.UploadedAt).ThenBy(x => x.Id)
            .ToListAsync(ct);

    public Task<int> CountPendingFilesAsync(Guid assignmentId, Guid studentId, CancellationToken ct) =>
        Files.CountAsync(x => x.AssignmentId == assignmentId && x.UploadedBy == studentId &&
            !x.IsInstruction && x.SubmissionId == null && !x.Removed, ct);

    public async Task<IReadOnlyList<AssignmentSubmission>> ListVersionsAsync(Guid assignmentId, Guid studentId,
        CancellationToken ct) => await Submissions.AsNoTracking().Include(x => x.Files)
        .Where(x => x.AssignmentId == assignmentId && x.StudentId == studentId)
        .OrderByDescending(x => x.Version).ToListAsync(ct);

    public async Task<IReadOnlySet<Guid>> FindSubmittersAsync(Guid[] assignmentIds, Guid studentId, CancellationToken ct) =>
        (await Submissions.AsNoTracking().Where(x => x.StudentId == studentId && assignmentIds.Contains(x.AssignmentId))
            .Select(x => x.AssignmentId).Distinct().ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlyDictionary<Guid, (int Count, DateTime Last, bool Late, Guid LatestId, bool LatestIsGraded)>> SummarizeAsync(Guid assignmentId,
        Guid[] studentIds, CancellationToken ct)
    {
        var rows = await Submissions.AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId && studentIds.Contains(x.StudentId))
            .Select(x => new { x.StudentId, x.Version, x.SubmittedAt, x.IsLate, x.Id, x.Score }).ToListAsync(ct);
        return rows.GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g =>
        {
            var last = g.MaxBy(x => x.Version)!;
            return (g.Count(), last.SubmittedAt, last.IsLate, last.Id, last.Score.HasValue);
        });
    }

    public Task<bool> HasSubmissionsAsync(Guid assignmentId, CancellationToken ct) =>
        Submissions.AnyAsync(x => x.AssignmentId == assignmentId, ct);

    public Task<AssignmentSubmission?> FindSubmissionAsync(Guid assignmentId, Guid studentId, Guid submissionId, CancellationToken ct) =>
        Submissions.Include(x => x.Files).SingleOrDefaultAsync(x => x.AssignmentId == assignmentId &&
            x.StudentId == studentId && x.Id == submissionId, ct);

    public Task<AssignmentStudentResult?> FindResultAsync(Guid assignmentId, Guid studentId, bool tracking, CancellationToken ct) =>
        (tracking ? db.AssignmentStudentResults : db.AssignmentStudentResults.AsNoTracking())
            .SingleOrDefaultAsync(x => x.AssignmentId == assignmentId && x.StudentId == studentId, ct);

    public async Task<IReadOnlyDictionary<Guid, Guid>> ListEffectiveAsync(Guid assignmentId, Guid[] studentIds, CancellationToken ct) =>
        await db.AssignmentStudentResults.AsNoTracking().Where(x => x.AssignmentId == assignmentId &&
                studentIds.Contains(x.StudentId) && x.EffectiveSubmissionId.HasValue)
            .ToDictionaryAsync(x => x.StudentId, x => x.EffectiveSubmissionId!.Value, ct);

    public Task<bool> HasGradesAsync(Guid assignmentId, CancellationToken ct) =>
        Submissions.AnyAsync(x => x.AssignmentId == assignmentId && x.Score != null, ct);

    public Task<AssignmentSubmission?> FindPublishedEffectiveAsync(Guid classId, Guid assignmentId, Guid studentId,
        CancellationToken ct) =>
        (from result in db.AssignmentStudentResults.AsNoTracking()
         join submission in Submissions.AsNoTracking() on result.EffectiveSubmissionId equals (Guid?)submission.Id
         where result.AssignmentId == assignmentId && result.StudentId == studentId &&
             submission.AssignmentId == assignmentId && submission.StudentId == studentId && submission.Score != null &&
             db.GradebookPublications.Any(p => p.ClassId == classId && p.AssignmentId == assignmentId)
         select submission).SingleOrDefaultAsync(ct);

    public Task<AssignmentStudentResult?> FindVisibleFeedbackAsync(Guid classId, Guid assignmentId, Guid studentId,
        CancellationToken ct) =>
        (from result in db.AssignmentStudentResults.AsNoTracking()
         join assignment in db.ClassAssignments.AsNoTracking() on result.AssignmentId equals assignment.Id
         where assignment.ClassId == classId && result.AssignmentId == assignmentId && result.StudentId == studentId &&
             (assignment.Kind == ToeicSpace.Classroom.Domain.Enums.AssignmentKind.PracticeSet ||
              db.GradebookPublications.Any(p => p.ClassId == classId && p.AssignmentId == assignmentId))
         select result).SingleOrDefaultAsync(ct);

    public void AddResult(AssignmentStudentResult result) => db.AssignmentStudentResults.Add(result);
    public void AddFile(AssignmentFile file) => Files.Add(file);
    public void AddSubmission(AssignmentSubmission submission) => Submissions.Add(submission);
}
