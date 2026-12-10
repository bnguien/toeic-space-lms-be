namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record ClassReportDto(
    IReadOnlyList<ClassReportRowDto> Rows,
    int Total,
    int Page,
    int PageSize);
