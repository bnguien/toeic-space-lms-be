namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record GradebookDto(
    GradebookClassInfo Class,
    GradebookSummaryDto Summary,
    IReadOnlyList<GradebookAssignmentDto> Assignments,
    IReadOnlyList<GradebookRowDto> Rows,
    int Total,
    int Page,
    int PageSize);
