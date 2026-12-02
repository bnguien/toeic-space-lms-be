using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Gradebook;

public enum AssignmentKind
{
    Test,
    PracticeSet
}

/// <summary>An assignment given to a class. Supplied by <see cref="IClassAssignmentSource"/> (mock until Class Assignments ships).</summary>
public sealed record ClassAssignmentRef(
    Guid AssignmentId,
    Guid ClassId,
    string Title,
    AssignmentKind Kind,
    Guid SourceId,
    DateTime AvailableFrom,
    DateTime? DueAt,
    bool RequiresPublication);

/// <summary>A completed attempt as reported by the Assessment service.</summary>
public sealed record AssessmentAttempt(
    Guid AttemptId,
    Guid UserId,
    Guid? TestId,
    Guid? PracticeSetId,
    string Mode,
    string Title,
    DateTime StartTime,
    DateTime? EndTime,
    int DurationSeconds,
    int TotalScore,
    int ListeningScore,
    int ReadingScore,
    int TotalCorrect,
    int TotalQuestions)
{
    public DateTime SubmittedAt => EndTime ?? StartTime;
}

public sealed record GradebookSourceRef(AssignmentKind Kind, Guid Id);

public interface IClassAssignmentSource
{
    Task<IReadOnlyList<ClassAssignmentRef>> GetAssignmentsAsync(Guid classId, CancellationToken ct);
}

public interface IAssessmentResultsClient
{
    /// <exception cref="ToeicSpace.Classroom.Domain.Exceptions.ClassRuleException">503 when Assessment is unreachable.</exception>
    Task<IReadOnlyList<AssessmentAttempt>> GetAttemptsAsync(
        IReadOnlyCollection<Guid> userIds, IReadOnlyCollection<GradebookSourceRef> sources, CancellationToken ct);
}

public sealed record GradebookClassInfo(
    Guid ClassId, string Code, string Name, ClassStatus Status, DateOnly? StartDate, DateOnly? EndDate, string? TeacherName);

public sealed record GradebookStudent(Guid StudentId, string Name, string Email, DateTime EnrolledAt);

public sealed record AttendanceCounts(int Present, int Late, int Absent, int Excused)
{
    public static readonly AttendanceCounts Empty = new(0, 0, 0, 0);
    public int Recorded => Present + Late + Absent + Excused;
}

public sealed record AttendanceEntry(Guid SessionId, string Title, DateTime StartAt, AttendanceStatus Status, string? Note);

public interface IGradebookDataReader
{
    Task<GradebookClassInfo?> GetClassAsync(Guid classId, CancellationToken ct);
    Task<IReadOnlyList<GradebookClassInfo>> ListClassesAsync(string? search, ClassStatus? status, int limit, CancellationToken ct);
    Task<bool> IsCurrentInstructorAsync(Guid classId, Guid teacherId, CancellationToken ct);
    Task<bool> HasEnrollmentAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<IReadOnlyList<GradebookStudent>> GetRosterAsync(Guid classId, CancellationToken ct);
    Task<GradebookStudent?> GetStudentAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, AttendanceCounts>> GetAttendanceAsync(Guid classId, CancellationToken ct);
    Task<IReadOnlyList<AttendanceEntry>> GetAttendanceHistoryAsync(Guid classId, Guid studentId, CancellationToken ct);
    Task<IReadOnlySet<Guid>> GetPublishedAssignmentIdsAsync(Guid classId, CancellationToken ct);
    Task SetPublicationAsync(Guid classId, Guid assignmentId, string assignmentTitle, Guid actorId, bool published, CancellationToken ct);
}

public interface IGradebookExporter
{
    byte[] ExportClass(GradebookDto gradebook);
    byte[] ExportReport(IReadOnlyList<ClassReportRowDto> rows);
}

public enum CellStatus
{
    NotStarted,
    Completed,
    Late,
    Overdue,
    /// <summary>Completed, but the score is not published to the student yet. Never carries a score.</summary>
    Pending
}

public sealed record GradebookAssignmentDto(
    Guid Id, string Title, AssignmentKind Kind, DateTime? DueAt, bool RequiresPublication, bool IsPublished,
    int CompletedCount, int OverdueCount, double? AveragePercent);

public sealed record GradebookCellDto(
    Guid AssignmentId, CellStatus Status, double? ScorePercent, int? RawScore, int? Correct, int? Total,
    Guid? AttemptId, DateTime? SubmittedAt, int AttemptCount);

public sealed record GradebookRowDto(
    Guid StudentId, string Name, string Email, int Assigned, int Completed, int Overdue, double CompletionRate,
    double? AveragePercent, double? AttendanceRate, int AttendanceRecorded, IReadOnlyList<GradebookCellDto> Cells);

public sealed record GradebookSummaryDto(
    int StudentCount, int AssignmentCount, double? AveragePercent, double CompletionRate, int OverdueCount,
    double? AttendanceRate);

public sealed record GradebookDto(
    GradebookClassInfo Class, GradebookSummaryDto Summary, IReadOnlyList<GradebookAssignmentDto> Assignments,
    IReadOnlyList<GradebookRowDto> Rows, int Total, int Page, int PageSize);

public sealed record AttemptHistoryItemDto(
    Guid AttemptId, Guid AssignmentId, string AssignmentTitle, string Title, DateTime SubmittedAt, bool IsLate,
    bool ScoreVisible, double? ScorePercent, int? RawScore, int? Correct, int? Total, int DurationSeconds);

public sealed record TrendPointDto(DateTime At, double ScorePercent, string AssignmentTitle);

public sealed record AttendanceSummaryDto(
    int Present, int Late, int Absent, int Excused, int Recorded, double? Rate, IReadOnlyList<AttendanceEntry> History);

public sealed record StudentProgressDto(
    GradebookClassInfo Class, Guid StudentId, string StudentName, string StudentEmail, GradebookRowDto Summary,
    IReadOnlyList<GradebookAssignmentDto> Assignments, IReadOnlyList<AttemptHistoryItemDto> History,
    IReadOnlyList<TrendPointDto> Trend, AttendanceSummaryDto Attendance);

public sealed record ClassReportRowDto(
    Guid ClassId, string Code, string Name, ClassStatus Status, string? TeacherName, int StudentCount,
    int AssignmentCount, double? AveragePercent, double CompletionRate, int OverdueCount, double? AttendanceRate);

public sealed record ClassReportDto(IReadOnlyList<ClassReportRowDto> Rows, int Total, int Page, int PageSize);

public sealed record GradebookQueryOptions(
    string? Search = null, string? Filter = null, string? Sort = null, bool Descending = false,
    int Page = 1, int PageSize = 25)
{
    public const int MaxPageSize = 100;
    public static readonly string[] Filters = ["all", "overdue", "incomplete", "lowAttendance"];
    public static readonly string[] Sorts = ["name", "average", "completion", "attendance", "overdue"];
}
