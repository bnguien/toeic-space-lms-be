using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportAdminClassReport;

public sealed class ExportAdminClassReportHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    IGradebookExporter exporter,
    TimeProvider clock) : IRequestHandler<ExportAdminClassReportQuery, byte[]>
{
    public async Task<byte[]> Handle(ExportAdminClassReportQuery request, CancellationToken ct) =>
        exporter.ExportReport(await GradebookSnapshotLoader.BuildReportRowsAsync(
            reader, assignmentSource, assessment, clock,
            request.Search, request.Status, request.Sort, request.Descending, ct));
}
