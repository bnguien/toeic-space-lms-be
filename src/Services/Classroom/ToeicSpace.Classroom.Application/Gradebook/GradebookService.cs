using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Gradebook;

/// <summary>
/// Orchestrates gradebook reads: authorises the caller against Classroom data, gathers roster, attendance and
/// assignments locally, asks Assessment only for the roster's completed attempts, then aggregates.
/// </summary>
public sealed class GradebookService(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    IGradebookExporter exporter,
    TimeProvider clock)
{
    public const int ReportMaxClasses = 200;
    private const string Admin = "Admin";
    private const string Teacher = "Teacher";

    private sealed record Snapshot(
        GradebookClassInfo Class, IReadOnlyList<GradebookStudent> Roster, IReadOnlyList<ClassAssignmentRef> Assignments,
        IReadOnlyList<AssessmentAttempt> Attempts, IReadOnlyDictionary<Guid, AttendanceCounts> Attendance,
        IReadOnlySet<Guid> Published);

    private static ClassRuleException NotFound() => ClassRuleException.NotFound();

    /// <summary>Wrong teacher, unknown class and deleted class are indistinguishable (404): no existence leak.</summary>
    private async Task<GradebookClassInfo> AuthorizeStaffAsync(Guid classId, Guid actor, string role, CancellationToken ct)
    {
        var info = await reader.GetClassAsync(classId, ct);
        if (info is null || info.Status == ClassStatus.Deleted) throw NotFound();
        if (role == Admin) return info;
        if (role == Teacher && await reader.IsCurrentInstructorAsync(classId, actor, ct)) return info;
        throw NotFound();
    }

    private async Task<Snapshot> LoadAsync(GradebookClassInfo info, Guid? onlyStudent, CancellationToken ct)
    {
        IReadOnlyList<GradebookStudent> roster = onlyStudent is { } id
            ? [await reader.GetStudentAsync(info.ClassId, id, ct) ?? new GradebookStudent(id, string.Empty, string.Empty, DateTime.MinValue)]
            : await reader.GetRosterAsync(info.ClassId, ct);

        var assignments = await assignmentSource.GetAssignmentsAsync(info.ClassId, ct);
        var attempts = roster.Count == 0 || assignments.Count == 0
            ? []
            : await assessment.GetAttemptsAsync([.. roster.Select(s => s.StudentId)],
                [.. assignments.Select(a => new GradebookSourceRef(a.Kind, a.SourceId)).Distinct()], ct);
        return new(info, roster, assignments, attempts, await reader.GetAttendanceAsync(info.ClassId, ct),
            await reader.GetPublishedAssignmentIdsAsync(info.ClassId, ct));
    }

    private IReadOnlyList<GradebookRowDto> Rows(Snapshot s, bool studentView)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var byUser = s.Attempts.ToLookup(a => a.UserId);
        return [.. s.Roster.Select(student => GradebookCalculator.BuildRow(student, s.Assignments,
            [.. byUser[student.StudentId]], s.Attendance.GetValueOrDefault(student.StudentId, AttendanceCounts.Empty),
            now, s.Published, studentView))];
    }

    private static GradebookQueryOptions Normalize(GradebookQueryOptions o)
    {
        var errors = new Dictionary<string, string[]>();
        if (o.Filter is not null && !GradebookQueryOptions.Filters.Contains(o.Filter))
            errors["filter"] = [$"Allowed values: {string.Join(", ", GradebookQueryOptions.Filters)}."];
        if (o.Sort is not null && !GradebookQueryOptions.Sorts.Contains(o.Sort))
            errors["sort"] = [$"Allowed values: {string.Join(", ", GradebookQueryOptions.Sorts)}."];
        if (errors.Count > 0) throw ClassRuleException.Validation(errors);
        return o with
        {
            Page = Math.Max(1, o.Page),
            PageSize = Math.Clamp(o.PageSize, 1, GradebookQueryOptions.MaxPageSize)
        };
    }

    private GradebookDto Build(Snapshot s, GradebookQueryOptions options, bool paged)
    {
        var all = Rows(s, studentView: false);
        var filtered = GradebookCalculator.Apply(all, options).ToList();
        var rows = paged ? [.. filtered.Skip((options.Page - 1) * options.PageSize).Take(options.PageSize)] : filtered;
        return new(s.Class, GradebookCalculator.BuildSummary(all, s.Assignments.Count, s.Attendance),
            GradebookCalculator.BuildAssignments(s.Assignments, all, s.Published), rows, filtered.Count,
            paged ? options.Page : 1, paged ? options.PageSize : filtered.Count);
    }

    public async Task<GradebookDto> GetGradebookAsync(
        Guid classId, Guid actor, string role, GradebookQueryOptions options, CancellationToken ct)
    {
        var normalized = Normalize(options);
        var info = await AuthorizeStaffAsync(classId, actor, role, ct);
        return Build(await LoadAsync(info, null, ct), normalized, paged: true);
    }

    public async Task<byte[]> ExportGradebookAsync(
        Guid classId, Guid actor, string role, GradebookQueryOptions options, CancellationToken ct)
    {
        var normalized = Normalize(options);
        var info = await AuthorizeStaffAsync(classId, actor, role, ct);
        return exporter.ExportClass(Build(await LoadAsync(info, null, ct), normalized, paged: false));
    }

    public async Task<StudentProgressDto> GetStudentProgressAsync(
        Guid classId, Guid studentId, Guid actor, string role, CancellationToken ct)
    {
        var info = await AuthorizeStaffAsync(classId, actor, role, ct);
        var roster = await reader.GetRosterAsync(classId, ct);
        if (roster.All(s => s.StudentId != studentId)) throw NotFound();
        return await BuildProgressAsync(await LoadAsync(info, studentId, ct), studentId, studentView: false, ct);
    }

    /// <summary>Student self-service. The student id comes from the token; unpublished scores never leave the server.</summary>
    public async Task<StudentProgressDto> GetMyResultsAsync(Guid classId, Guid studentId, CancellationToken ct)
    {
        var info = await reader.GetClassAsync(classId, ct);
        if (info is null || info.Status == ClassStatus.Deleted || !await reader.HasEnrollmentAsync(classId, studentId, ct))
            throw NotFound();
        return await BuildProgressAsync(await LoadAsync(info, studentId, ct), studentId, studentView: true, ct);
    }

    private async Task<StudentProgressDto> BuildProgressAsync(Snapshot s, Guid studentId, bool studentView, CancellationToken ct)
    {
        var rows = Rows(s, studentView);
        var row = rows[0];
        var student = s.Roster[0];

        var history = new List<AttemptHistoryItemDto>();
        foreach (var assignment in s.Assignments)
        {
            var visible = GradebookCalculator.IsVisible(assignment, s.Published.Contains(assignment.AssignmentId), studentView);
            foreach (var attempt in GradebookCalculator.AttemptsFor(assignment, s.Attempts.Where(a => a.UserId == studentId)))
            {
                var raw = string.Equals(attempt.Mode, "FullTest", StringComparison.OrdinalIgnoreCase) ? attempt.TotalScore : (int?)null;
                history.Add(new(attempt.AttemptId, assignment.AssignmentId, assignment.Title, attempt.Title,
                    attempt.SubmittedAt, GradebookCalculator.IsLate(assignment, attempt), visible,
                    visible ? GradebookCalculator.ScorePercent(attempt) : null, visible ? raw : null,
                    visible ? attempt.TotalCorrect : null, visible ? attempt.TotalQuestions : null,
                    attempt.DurationSeconds));
            }
        }

        history = [.. history.OrderByDescending(h => h.SubmittedAt)];
        var trend = history.Where(h => h.ScoreVisible && h.ScorePercent.HasValue).OrderBy(h => h.SubmittedAt)
            .Select(h => new TrendPointDto(h.SubmittedAt, h.ScorePercent!.Value, h.AssignmentTitle)).ToList();
        var counts = s.Attendance.GetValueOrDefault(studentId, AttendanceCounts.Empty);
        var attendance = new AttendanceSummaryDto(counts.Present, counts.Late, counts.Absent, counts.Excused,
            counts.Recorded, GradebookCalculator.AttendanceRate(counts),
            await reader.GetAttendanceHistoryAsync(s.Class.ClassId, studentId, ct));
        return new(s.Class, studentId, student.Name, student.Email, row,
            GradebookCalculator.BuildAssignments(s.Assignments, rows, s.Published), history, trend, attendance);
    }

    public async Task SetPublicationAsync(
        Guid classId, Guid assignmentId, Guid actor, string role, bool published, CancellationToken ct)
    {
        await AuthorizeStaffAsync(classId, actor, role, ct);
        var assignment = (await assignmentSource.GetAssignmentsAsync(classId, ct))
            .FirstOrDefault(a => a.AssignmentId == assignmentId)
            ?? throw new ClassRuleException("assignment_not_found", "Assignment not found.", 404);
        if (!assignment.RequiresPublication)
            throw new ClassRuleException("publication_not_required", "This assignment is always visible to students.", 409);
        await reader.SetPublicationAsync(classId, assignmentId, assignment.Title, actor, published, ct);
    }

    public async Task<ClassReportDto> GetReportAsync(
        string? search, ClassStatus? status, string? sort, bool descending, int page, int pageSize, CancellationToken ct)
    {
        var rows = await BuildReportRowsAsync(search, status, sort, descending, ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, GradebookQueryOptions.MaxPageSize);
        return new([.. rows.Skip((page - 1) * pageSize).Take(pageSize)], rows.Count, page, pageSize);
    }

    public async Task<byte[]> ExportReportAsync(
        string? search, ClassStatus? status, string? sort, bool descending, CancellationToken ct) =>
        exporter.ExportReport(await BuildReportRowsAsync(search, status, sort, descending, ct));

    private async Task<List<ClassReportRowDto>> BuildReportRowsAsync(
        string? search, ClassStatus? status, string? sort, bool descending, CancellationToken ct)
    {
        string[] sorts = ["name", "code", "students", "average", "completion", "attendance", "overdue"];
        if (sort is not null && !sorts.Contains(sort))
            throw ClassRuleException.Validation(new Dictionary<string, string[]>
                { ["sort"] = [$"Allowed values: {string.Join(", ", sorts)}."] });

        var rows = new List<ClassReportRowDto>();
        foreach (var info in await reader.ListClassesAsync(search, status, ReportMaxClasses, ct))
        {
            if (info.Status == ClassStatus.Deleted) continue;
            var s = await LoadAsync(info, null, ct);
            var all = Rows(s, studentView: false);
            var summary = GradebookCalculator.BuildSummary(all, s.Assignments.Count, s.Attendance);
            rows.Add(new(info.ClassId, info.Code, info.Name, info.Status, info.TeacherName, summary.StudentCount,
                summary.AssignmentCount, summary.AveragePercent, summary.CompletionRate, summary.OverdueCount,
                summary.AttendanceRate));
        }

        Func<ClassReportRowDto, object> key = (sort ?? "name") switch
        {
            "code" => r => r.Code,
            "students" => r => (double)r.StudentCount,
            "average" => r => r.AveragePercent ?? -1d,
            "completion" => r => r.CompletionRate,
            "attendance" => r => r.AttendanceRate ?? -1d,
            "overdue" => r => (double)r.OverdueCount,
            _ => r => r.Name
        };
        var comparer = Comparer<object>.Create((x, y) => x is string a && y is string b
            ? string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase)
            : Comparer<double>.Default.Compare(Convert.ToDouble(x), Convert.ToDouble(y)));
        return [.. descending ? rows.OrderByDescending(key, comparer) : rows.OrderBy(key, comparer)];
    }
}
