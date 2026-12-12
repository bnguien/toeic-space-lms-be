using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Gradebook;

/// <summary>Pure aggregation rules for the gradebook. No I/O, so every rule is unit-testable.</summary>
public static class GradebookCalculator
{
    public const double FullTestMaxScore = 990d;
    public const double LowAttendanceThreshold = 80d;

    /// <summary>FullTest: TotalScore/990. Practice and PartPractice: correct/total. Always 0-100.</summary>
    public static double? ScorePercent(AssessmentAttempt attempt)
    {
        if (string.Equals(attempt.Mode, "FullTest", StringComparison.OrdinalIgnoreCase))
            return Percent(attempt.TotalScore * 100d / FullTestMaxScore);
        return attempt.TotalQuestions <= 0 ? null : Percent(attempt.TotalCorrect * 100d / attempt.TotalQuestions);
    }

    public static double Percent(double value) =>
        Math.Round(Math.Clamp(value, 0d, 100d), 1, MidpointRounding.AwayFromZero);

    public static IReadOnlyList<AssessmentAttempt> AttemptsFor(
        ClassAssignmentRef assignment, Guid studentId, IEnumerable<AssessmentAttempt> attempts) =>
        attempts.Where(a => a.UserId == studentId && a.AssignmentId == assignment.AssignmentId
                && a.Status == "Completed" && a.EndTime.HasValue
                && a.StartTime >= assignment.AvailableFrom
                && (assignment.Kind == AssignmentKind.Test
                    ? a.TestId == assignment.SourceId && a.PracticeSetId == null
                    : a.PracticeSetId == assignment.SourceId && a.TestId == null))
            .ToList();

    /// <summary>The official attempt is the best score; ties go to the earliest submission.</summary>
    public static AssessmentAttempt? Official(IReadOnlyList<AssessmentAttempt> attempts) =>
        attempts.OrderByDescending(a => ScorePercent(a) ?? -1d).ThenBy(a => a.SubmittedAt).FirstOrDefault();

    public static bool IsLate(ClassAssignmentRef assignment, AssessmentAttempt attempt) =>
        assignment.DueAt is { } due && attempt.SubmittedAt > due;

    public static bool IsVisible(ClassAssignmentRef assignment, bool published, bool studentView) =>
        !studentView || !assignment.RequiresPublication || published;

    public static GradebookCellDto BuildCell(
        ClassAssignmentRef assignment, Guid studentId, IReadOnlyList<AssessmentAttempt> studentAttempts, DateTime now,
        bool published, bool studentView)
    {
        var matched = AttemptsFor(assignment, studentId, studentAttempts);
        var official = Official(matched);
        if (official is null)
        {
            var overdue = assignment.DueAt is { } due && due < now;
            return new(assignment.AssignmentId, overdue ? CellStatus.Overdue : CellStatus.NotStarted,
                null, null, null, null, null, null, 0);
        }

        if (!IsVisible(assignment, published, studentView))
            return new(assignment.AssignmentId, CellStatus.Pending, null, null, null, null, null,
                official.SubmittedAt, matched.Count);

        var raw = string.Equals(official.Mode, "FullTest", StringComparison.OrdinalIgnoreCase) ? official.TotalScore : (int?)null;
        return new(assignment.AssignmentId, IsLate(assignment, official) ? CellStatus.Late : CellStatus.Completed,
            ScorePercent(official), raw, official.TotalCorrect, official.TotalQuestions, official.AttemptId,
            official.SubmittedAt, matched.Count);
    }

    private static GradebookCellDto BuildFileCell(ClassAssignmentRef assignment, Guid studentId,
        IReadOnlyList<FileGradebookEntry> entries, DateTime now, bool published, bool studentView)
    {
        var submissions = entries.Where(e => e.StudentId == studentId && e.AssignmentId == assignment.AssignmentId).ToList();
        var latest = submissions.MaxBy(e => e.Version);
        var effective = submissions.SingleOrDefault(e => e.IsEffective && e.Score.HasValue);
        var visible = effective is not null && (!studentView || (published && effective.IsPublished));
        var shown = visible ? effective : latest;
        var maxScore = assignment.MaxScore ?? 100m;
        var status = latest is null
            ? assignment.DueAt < now ? CellStatus.Overdue : CellStatus.NotStarted
            : visible
                ? effective!.IsLate ? CellStatus.Late : CellStatus.Completed
                : CellStatus.Submitted;
        var score = visible ? effective!.Score : null;
        var gradingStatus = latest is null ? null :
            visible ? published ? "Published" : "GradedUnpublished" :
            studentView ? "AwaitingResult" : latest.Score.HasValue ? "GradedNotSelected" : "Ungraded";
        return new(assignment.AssignmentId, status,
            score is { } points ? Percent((double)(points * 100m / maxScore)) : null,
            null, null, null, null, shown is null ? null : DateTime.SpecifyKind(shown.SubmittedAt, DateTimeKind.Utc), 0,
            score, maxScore, visible ? effective!.SubmissionId : null, latest?.SubmissionId, submissions.Count,
            gradingStatus, shown?.IsLate, latest is not null && !studentView ? latest.Score.HasValue : null);
    }

    /// <summary>(Present + Late) / (Present + Late + Absent) as a percentage; Excused is excluded. Null without data.</summary>
    public static double? AttendanceRate(AttendanceCounts counts)
    {
        var denominator = counts.Present + counts.Late + counts.Absent;
        return denominator == 0 ? null : Percent((counts.Present + counts.Late) * 100d / denominator);
    }

    public static double? Average(IEnumerable<double?> values)
    {
        var scored = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return scored.Count == 0 ? null : Percent(scored.Average());
    }

    public static bool IsCompleted(CellStatus status) => status is CellStatus.Completed or CellStatus.Late or CellStatus.Pending or CellStatus.Submitted;

    public static GradebookRowDto BuildRow(
        GradebookStudent student, IReadOnlyList<ClassAssignmentRef> assignments,
        IReadOnlyList<AssessmentAttempt> studentAttempts, AttendanceCounts attendance, DateTime now,
        IReadOnlySet<Guid> published, bool studentView, IReadOnlyList<FileGradebookEntry>? fileResults = null)
    {
        var cells = assignments
            .Select(a => a.Kind == AssignmentKind.FileAssignment
                ? BuildFileCell(a, student.StudentId, fileResults ?? [], now, published.Contains(a.AssignmentId), studentView)
                : BuildCell(a, student.StudentId, studentAttempts, now, published.Contains(a.AssignmentId), studentView))
            .ToList();
        var completed = cells.Count(c => IsCompleted(c.Status));
        return new(student.StudentId, student.Name, student.Email, assignments.Count, completed,
            cells.Count(c => c.Status == CellStatus.Overdue),
            assignments.Count == 0 ? 0 : Percent(completed * 100d / assignments.Count),
            Average(cells.Select(c => c.ScorePercent)), AttendanceRate(attendance), attendance.Recorded, cells);
    }

    public static IReadOnlyList<GradebookAssignmentDto> BuildAssignments(
        IReadOnlyList<ClassAssignmentRef> assignments, IReadOnlyList<GradebookRowDto> rows,
        IReadOnlySet<Guid> published) =>
        assignments.Select((a, index) =>
        {
            var cells = rows.Select(r => r.Cells[index]).ToList();
            return new GradebookAssignmentDto(a.AssignmentId, a.Title, a.Kind, a.DueAt, a.RequiresPublication,
                !a.RequiresPublication || published.Contains(a.AssignmentId),
                cells.Count(c => IsCompleted(c.Status)), cells.Count(c => c.Status == CellStatus.Overdue),
                Average(cells.Select(c => c.ScorePercent)), a.MaxScore);
        }).ToList();

    public static GradebookSummaryDto BuildSummary(
        IReadOnlyList<GradebookRowDto> rows, int assignmentCount, IReadOnlyDictionary<Guid, AttendanceCounts> attendance)
    {
        var slots = rows.Count * assignmentCount;
        var counts = rows.Select(r => attendance.GetValueOrDefault(r.StudentId, AttendanceCounts.Empty)).ToList();
        var total = new AttendanceCounts(counts.Sum(c => c.Present), counts.Sum(c => c.Late),
            counts.Sum(c => c.Absent), counts.Sum(c => c.Excused));
        return new(rows.Count, assignmentCount, Average(rows.SelectMany(r => r.Cells).Select(c => c.ScorePercent)),
            slots == 0 ? 0 : Percent(rows.Sum(r => r.Completed) * 100d / slots), rows.Sum(r => r.Overdue),
            AttendanceRate(total));
    }

    public static IEnumerable<GradebookRowDto> Apply(IEnumerable<GradebookRowDto> rows, GradebookQueryOptions options)
    {
        var query = rows;
        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            var term = options.Search.Trim();
            query = query.Where(r => r.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Email.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = (options.Filter ?? "all") switch
        {
            "overdue" => query.Where(r => r.Overdue > 0),
            "incomplete" => query.Where(r => r.Completed < r.Assigned),
            "lowAttendance" => query.Where(r => r.AttendanceRate is { } rate && rate < LowAttendanceThreshold),
            _ => query
        };

        Func<GradebookRowDto, object?> key = (options.Sort ?? "name") switch
        {
            "average" => r => r.AveragePercent ?? -1d,
            "completion" => r => r.CompletionRate,
            "attendance" => r => r.AttendanceRate ?? -1d,
            "overdue" => r => r.Overdue,
            _ => r => r.Name
        };
        var comparer = Comparer<object?>.Create((x, y) => x is string a && y is string b
            ? string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase)
            : Comparer<double>.Default.Compare(Convert.ToDouble(x), Convert.ToDouble(y)));
        return options.Descending
            ? query.OrderByDescending(key, comparer).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            : query.OrderBy(key, comparer).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase);
    }
}
