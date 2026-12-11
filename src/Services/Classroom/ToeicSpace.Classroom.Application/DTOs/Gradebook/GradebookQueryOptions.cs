namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookQueryOptions(
    string? Search = null,
    string? Filter = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = 25)
{
    public const int MaxPageSize = 100;
    public const int ReportMaxClasses = 200;
    public static readonly string[] Filters = ["all", "overdue", "incomplete", "lowAttendance"];
    public static readonly string[] Sorts = ["name", "average", "completion", "attendance", "overdue"];
}
