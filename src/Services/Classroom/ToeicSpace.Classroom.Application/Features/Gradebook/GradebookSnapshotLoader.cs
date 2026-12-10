using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Gradebook;

internal static class GradebookSnapshotLoader
{
    public const int ReportMaxClasses = 200;
    public static readonly string[] ReportSorts = ["name", "code", "students", "average", "completion", "attendance", "overdue"];
    private const string Admin = "Admin";
    private const string Teacher = "Teacher";

    public static ClassRuleException NotFound() => ClassRuleException.NotFound();

    /// <summary>Wrong teacher, unknown class and deleted class are indistinguishable (404): no existence leak.</summary>
    public static async Task<GradebookClassInfo> AuthorizeStaffAsync(
        IGradebookDataReader reader, Guid classId, Guid actor, string role, CancellationToken ct)
    {
        var info = await reader.GetClassAsync(classId, ct);
        if (info is null || info.Status == ClassStatus.Deleted) throw NotFound();
        if (role == Admin) return info;
        if (role == Teacher && await reader.IsCurrentInstructorAsync(classId, actor, ct)) return info;
        throw NotFound();
    }

    public static async Task<GradebookSnapshot> LoadAsync(
        IGradebookDataReader reader,
        IClassAssignmentSource assignmentSource,
        IAssessmentResultsClient assessment,
        GradebookClassInfo info,
        Guid? onlyStudent,
        CancellationToken ct)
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

    public static IReadOnlyList<GradebookRowDto> BuildRows(GradebookSnapshot s, TimeProvider clock, bool studentView)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var byUser = s.Attempts.ToLookup(a => a.UserId);
        return [.. s.Roster.Select(student => GradebookCalculator.BuildRow(student, s.Assignments,
            [.. byUser[student.StudentId]], s.Attendance.GetValueOrDefault(student.StudentId, AttendanceCounts.Empty),
            now, s.Published, studentView))];
    }

    public static GradebookQueryOptions Normalize(GradebookQueryOptions o)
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

    public static GradebookDto BuildGradebook(
        GradebookSnapshot s, GradebookQueryOptions options, TimeProvider clock, bool paged)
    {
        var all = BuildRows(s, clock, studentView: false);
        var filtered = GradebookCalculator.Apply(all, options).ToList();
        var rows = paged ? [.. filtered.Skip((options.Page - 1) * options.PageSize).Take(options.PageSize)] : filtered;
        return new(s.Class, GradebookCalculator.BuildSummary(all, s.Assignments.Count, s.Attendance),
            GradebookCalculator.BuildAssignments(s.Assignments, all, s.Published), rows, filtered.Count,
            paged ? options.Page : 1, paged ? options.PageSize : filtered.Count);
    }

    public static async Task<StudentProgressDto> BuildProgressAsync(
        IGradebookDataReader reader, TimeProvider clock, GradebookSnapshot s, Guid studentId, bool studentView, CancellationToken ct)
    {
        var rows = BuildRows(s, clock, studentView);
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

    public static async Task<List<ClassReportRowDto>> BuildReportRowsAsync(
        IGradebookDataReader reader,
        IClassAssignmentSource assignmentSource,
        IAssessmentResultsClient assessment,
        TimeProvider clock,
        string? search,
        ClassStatus? status,
        string? sort,
        bool descending,
        CancellationToken ct)
    {
        if (sort is not null && !ReportSorts.Contains(sort))
            throw ClassRuleException.Validation(new Dictionary<string, string[]>
                { ["sort"] = [$"Allowed values: {string.Join(", ", ReportSorts)}."] });

        var rows = new List<ClassReportRowDto>();
        foreach (var info in await reader.ListClassesAsync(search, status, GradebookQueryOptions.ReportMaxClasses, ct))
        {
            if (info.Status == ClassStatus.Deleted) continue;
            var s = await LoadAsync(reader, assignmentSource, assessment, info, null, ct);
            var all = BuildRows(s, clock, studentView: false);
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
