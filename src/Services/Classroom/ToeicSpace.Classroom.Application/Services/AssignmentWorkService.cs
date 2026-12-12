using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Services;

public sealed class AssignmentWorkService(ClassAccessService classes, StudentAssignmentAccess studentAccess,
    IClassAssignmentRepository assignments, IAssignmentWorkRepository work, IGradebookDataReader roster,
    IObjectStorageService storage, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<AssignmentWorkService> logger)
{
    public const long MaxFileBytes = 500L * 1024 * 1024;
    public const long MaxUploadRequestBytes = MaxFileBytes + 1024 * 1024;

    private const int MaxFiles = 10;
    private const int MaxPending = 20;
    private static readonly IReadOnlyDictionary<string, string> DocumentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf", [".doc"] = "application/msword",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xls"] = "application/vnd.ms-excel",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".ppt"] = "application/vnd.ms-powerpoint",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
            [".webp"] = "image/webp", [".gif"] = "image/gif",
            [".mp3"] = "audio/mpeg", [".m4a"] = "audio/mp4", [".wav"] = "audio/wav",
            [".ogg"] = "audio/ogg", [".webm"] = "audio/webm"
        };

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static ClassRuleException FileNotFound() => new("assignment_file_not_found", "Assignment file not found.", 404);
    private static AssignmentFileDto FileDto(AssignmentFile file) => new(file.Id, file.FileName, file.ContentType, file.SizeBytes);
    internal static AssignmentSubmissionDto VersionDto(AssignmentSubmission entry) =>
        new(entry.Id, entry.Version, DateTime.SpecifyKind(entry.SubmittedAt, DateTimeKind.Utc),
            entry.IsLate ? "Late" : "Submitted", [.. entry.Files.OrderBy(f => f.Id).Select(FileDto)]);

    private static AssignmentSubmissionDto GradedVersion(AssignmentSubmission entry) =>
        VersionDto(entry) with { Grade = AssignmentGradingService.GradeDto(entry) };

    private static string Status(ClassAssignment assignment, DateTime now, bool? late) => late switch
    {
        true => "Late", false => "Submitted",
        null => assignment.DueAt < now ? "Overdue" : "NotSubmitted"
    };

    private async Task<ClassAssignment> FindAsync(Guid classId, Guid assignmentId, bool tracking, CancellationToken ct) =>
        await assignments.GetAsync(classId, assignmentId, tracking, ct) ?? throw ClassRuleException.AssignmentNotFound();

    private static void RequireFileAssignment(ClassAssignment assignment)
    {
        if (assignment.Kind != AssignmentKind.FileAssignment)
            throw new ClassRuleException("assignment_requires_assessment", "This assignment does not accept files.", 409);
    }

    private void EnsureOpen(ClassAssignment assignment, bool isOpen)
    {
        studentAccess.EnsureNotClosed(assignment);
        if (!isOpen || !assignment.IsOpenAt(Now))
            throw new ClassRuleException("assignment_not_open", "This assignment is not open.", 409);
    }

    public async Task<AssignmentFileDto> UploadAsync(Guid classId, Guid assignmentId, Guid actor, bool staff, bool admin,
        string name, string contentType, long size, Stream content, CancellationToken ct)
    {
        var fileName = Path.GetFileName(name.Replace('\\', '/'));
        if (fileName.Length is < 1 or > 255 || fileName.Any(char.IsControl) || size is <= 0 or > MaxFileBytes ||
            !DocumentTypes.TryGetValue(Path.GetExtension(fileName), out var mediaType) ||
            (!string.Equals(contentType, mediaType, StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(contentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase)))
            throw new ClassRuleException("invalid_assignment_file", $"Use a supported file format no larger than {MaxFileBytes / (1024 * 1024)} MB.");

        await ValidateUploadAsync(classId, assignmentId, actor, staff, admin, ct);
        var file = new AssignmentFile
        {
            AssignmentId = assignmentId, UploadedBy = actor, IsInstruction = staff, FileName = fileName,
            ContentType = mediaType, SizeBytes = size, UploadedAt = Now,
            ObjectKey = $"assignments/{assignmentId:D}/{(staff ? "instructions" : "submissions")}/{Guid.NewGuid():N}"
        };
        await storage.UploadAsync(file.ObjectKey, content, mediaType, ct);

        ClassAssignment assignment;
        try
        {
            assignment = await FindAsync(classId, assignmentId, true, ct);
            await ValidateUploadAsync(classId, assignmentId, actor, staff, admin, ct);
        }
        catch
        {
            await DeleteBlobAsync(file.ObjectKey);
            throw;
        }

        assignment.Revision = Guid.NewGuid();
        work.AddFile(file);
        // After a save error the commit outcome could be unknown. Keep the blob for reconciliation.
        await unitOfWork.SaveChangesAsync(ct);
        return FileDto(file);
    }

    private async Task ValidateUploadAsync(Guid classId, Guid assignmentId, Guid actor, bool staff, bool admin, CancellationToken ct)
    {
        if (staff)
        {
            await classes.EnsureEditableAsync(classId, actor, admin, ct);
            await FindAsync(classId, assignmentId, false, ct);
            if ((await work.ListInstructionFilesAsync(assignmentId, ct)).Count >= MaxFiles)
                throw new ClassRuleException("assignment_file_limit", "Too many instruction files.", 409);
            return;
        }

        var (assignment, isOpen) = await studentAccess.GetAsync(actor, classId, assignmentId, ct);
        RequireFileAssignment(assignment);
        EnsureOpen(assignment, isOpen);
        if (assignment.MaxAttempts is { } max && (await work.ListVersionsAsync(assignmentId, actor, ct)).Count >= max)
            throw LimitReached();
        if (await work.CountPendingFilesAsync(assignmentId, actor, ct) >= MaxPending)
            throw new ClassRuleException("assignment_file_limit", "Too many pending files.", 409);
    }

    public async Task<AssignmentSubmissionDto> SubmitAsync(Guid classId, Guid assignmentId, Guid studentId,
        Guid requestId, Guid[] fileIds, CancellationToken ct)
    {
        if (requestId == Guid.Empty || fileIds is not { Length: > 0 and <= MaxFiles } ||
            fileIds.Distinct().Count() != fileIds.Length)
            throw new ClassRuleException("invalid_assignment_submission", "A request ID and 1–10 distinct uploaded files are required.");

        // Load the revision before checking policy and usage. A concurrent submission or policy edit then fails the same atomic save.
        await classes.EnsureStudentAsync(classId, studentId, ct);
        var assignment = await FindAsync(classId, assignmentId, true, ct);
        var (_, isOpen) = await studentAccess.GetAsync(studentId, classId, assignmentId, ct);
        RequireFileAssignment(assignment);
        var versions = await work.ListVersionsAsync(assignmentId, studentId, ct);
        if (versions.FirstOrDefault(x => x.RequestId == requestId) is { } replay)
            return MatchReplay(replay, fileIds);

        EnsureOpen(assignment, isOpen);
        if (assignment.MaxAttempts is { } limit && versions.Count >= limit) throw LimitReached();
        var files = await work.FindPendingFilesAsync(assignmentId, studentId, fileIds, ct);
        if (files.Count != fileIds.Length) throw FileNotFound();

        var now = Now;
        if (assignment.IsClosedAt(now))
            throw new ClassRuleException("assignment_closed", "This assignment is closed.", 409);
        var submission = new AssignmentSubmission
        {
            AssignmentId = assignmentId, StudentId = studentId, RequestId = requestId,
            Version = versions.Count + 1, SubmittedAt = now, IsLate = assignment.DueAt < now
        };
        foreach (var file in files)
        {
            file.SubmissionId = submission.Id;
            submission.Files.Add(file);
        }
        assignment.Revision = Guid.NewGuid();
        work.AddSubmission(submission);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ClassRuleException ex) when (ex.StatusCode == 409)
        {
            var committed = (await work.ListVersionsAsync(assignmentId, studentId, ct))
                .FirstOrDefault(x => x.RequestId == requestId);
            if (committed is not null) return MatchReplay(committed, fileIds);
            throw;
        }

        return VersionDto(submission);
    }

    private static AssignmentSubmissionDto MatchReplay(AssignmentSubmission submission, Guid[] fileIds)
    {
        if (!submission.Files.Select(x => x.Id).ToHashSet().SetEquals(fileIds))
            throw new ClassRuleException("submission_request_conflict", "This request ID was already used with different files.", 409);
        return VersionDto(submission);
    }

    private static ClassRuleException LimitReached() =>
        new("assignment_submission_limit_reached", "The assignment submission limit has been reached.", 409);

    public async Task<IReadOnlyList<AssignmentFileDto>> InstructionsAsync(Guid classId, Guid assignmentId,
        Guid actor, bool staff, bool admin, CancellationToken ct)
    {
        await AuthorizeReadAsync(classId, assignmentId, actor, staff, admin, ct);
        return [.. (await work.ListInstructionFilesAsync(assignmentId, ct)).Select(FileDto)];
    }

    private async Task AuthorizeReadAsync(Guid classId, Guid assignmentId, Guid actor, bool staff, bool admin, CancellationToken ct)
    {
        if (staff)
        {
            await classes.EnsureStaffAsync(classId, actor, admin, ct);
            await FindAsync(classId, assignmentId, false, ct);
        }
        else await studentAccess.GetAsync(actor, classId, assignmentId, ct);
    }

    public async Task<string> DownloadAsync(Guid classId, Guid assignmentId, Guid fileId, Guid actor,
        bool staff, bool admin, CancellationToken ct)
    {
        await AuthorizeReadAsync(classId, assignmentId, actor, staff, admin, ct);
        var file = await work.FindFileAsync(assignmentId, fileId, false, ct) ?? throw FileNotFound();
        if (!file.IsInstruction && (file.SubmissionId is null || (!staff && file.UploadedBy != actor)))
            throw FileNotFound();
        return await storage.GenerateDownloadUrlAsync(file.ObjectKey, file.FileName, TimeSpan.FromMinutes(5), ct);
    }

    public async Task RemoveAsync(Guid classId, Guid assignmentId, Guid fileId, Guid actor, bool staff, bool admin, CancellationToken ct)
    {
        if (staff) await classes.EnsureEditableAsync(classId, actor, admin, ct);
        else await studentAccess.GetAsync(actor, classId, assignmentId, ct);

        var assignment = await FindAsync(classId, assignmentId, true, ct);
        var file = await work.FindFileAsync(assignmentId, fileId, true, ct) ?? throw FileNotFound();
        if (file.IsInstruction != staff || file.SubmissionId is not null || (!staff && file.UploadedBy != actor))
            throw FileNotFound();
        file.Removed = true;
        assignment.Revision = Guid.NewGuid();
        await unitOfWork.SaveChangesAsync(ct);
        await DeleteBlobAsync(file.ObjectKey);
    }

    private async Task DeleteBlobAsync(string key)
    {
        try
        {
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await storage.DeleteAsync(key, budget.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not clean up an unreferenced assignment object.");
        }
    }

    public async Task<AssignmentSubmissionHistoryDto> MyHistoryAsync(Guid classId, Guid assignmentId, Guid studentId,
        CancellationToken ct)
    {
        var (assignment, isOpen) = await studentAccess.GetAsync(studentId, classId, assignmentId, ct);
        RequireFileAssignment(assignment);
        var versions = await work.ListVersionsAsync(assignmentId, studentId, ct);
        int? remaining = assignment.MaxAttempts is { } max ? Math.Max(0, max - versions.Count) : null;
        var pending = await work.ListPendingFilesAsync(assignmentId, studentId, ct);
        var canSubmit = isOpen && remaining is not 0;
        var published = (await roster.GetPublishedAssignmentIdsAsync(classId, ct)).Contains(assignmentId);
        var effective = published ? await work.FindPublishedEffectiveAsync(classId, assignmentId, studentId, ct) : null;
        return new(assignment.MaxAttempts, versions.Count, remaining, canSubmit, canSubmit && pending.Count < MaxPending,
            Status(assignment, Now, versions.FirstOrDefault()?.IsLate),
            [.. versions.Select(v => VersionDto(v) with
                { Grade = effective?.Id == v.Id ? AssignmentGradingService.GradeDto(effective!) : null })],
            [.. pending.Select(FileDto)], published, effective?.Id, assignment.MaxScore ?? 100m);
    }

    public async Task<IReadOnlyList<AssignmentSubmissionDto>> StaffHistoryAsync(Guid classId, Guid assignmentId, Guid studentId,
        Guid actor, bool admin, CancellationToken ct)
    {
        await classes.EnsureStaffAsync(classId, actor, admin, ct);
        var assignment = await FindAsync(classId, assignmentId, false, ct);
        RequireFileAssignment(assignment);
        return [.. (await work.ListVersionsAsync(assignmentId, studentId, ct)).Select(GradedVersion)];
    }

    public async Task<PagedResult<AssignmentSubmissionRosterRow>> RosterAsync(Guid classId, Guid assignmentId,
        Guid actor, bool admin, int page, int pageSize, CancellationToken ct)
    {
        await classes.EnsureStaffAsync(classId, actor, admin, ct);
        var assignment = await FindAsync(classId, assignmentId, false, ct);
        RequireFileAssignment(assignment);
        var students = await roster.GetRosterAsync(classId, ct);
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(students.Count / (double)pageSize)));
        var slice = students.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        var ids = slice.Select(x => x.StudentId).ToArray();
        var summary = await work.SummarizeAsync(assignmentId, ids, ct);
        var effective = await work.ListEffectiveAsync(assignmentId, ids, ct);
        return new([.. slice.Select(s => summary.TryGetValue(s.StudentId, out var value)
            ? new AssignmentSubmissionRosterRow(s.StudentId, s.Name, value.Count,
                DateTime.SpecifyKind(value.Last, DateTimeKind.Utc), Status(assignment, Now, value.Late),
                value.LatestId, value.LatestIsGraded, effective.TryGetValue(s.StudentId, out var submissionId) ? submissionId : null)
            : new AssignmentSubmissionRosterRow(s.StudentId, s.Name, 0, null, Status(assignment, Now, null)))],
            page, pageSize, students.Count);
    }
}
