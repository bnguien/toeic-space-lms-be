using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportAdminClassReport;

public sealed record ExportAdminClassReportQuery(
    string? Search,
    ClassStatus? Status,
    string? Sort,
    bool Descending) : IRequest<byte[]>;
