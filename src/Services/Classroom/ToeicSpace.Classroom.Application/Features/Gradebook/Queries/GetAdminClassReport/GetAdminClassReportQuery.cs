using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetAdminClassReport;

public sealed record GetAdminClassReportQuery(
    string? Search,
    ClassStatus? Status,
    string? Sort,
    bool Descending,
    int Page = 1,
    int PageSize = 25) : IRequest<ClassReportDto>;
