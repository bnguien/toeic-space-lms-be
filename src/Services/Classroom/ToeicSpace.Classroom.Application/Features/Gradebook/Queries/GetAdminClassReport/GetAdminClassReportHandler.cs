using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetAdminClassReport;

public sealed class GetAdminClassReportHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    TimeProvider clock) : IRequestHandler<GetAdminClassReportQuery, ClassReportDto>
{
    public async Task<ClassReportDto> Handle(GetAdminClassReportQuery request, CancellationToken ct)
    {
        var rows = await GradebookSnapshotLoader.BuildReportRowsAsync(
            reader, assignmentSource, assessment, clock,
            request.Search, request.Status, request.Sort, request.Descending, ct);
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, GradebookQueryOptions.MaxPageSize);
        return new([.. rows.Skip((page - 1) * pageSize).Take(pageSize)], rows.Count, page, pageSize);
    }
}
