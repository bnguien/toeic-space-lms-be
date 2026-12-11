using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportGradebook;

public sealed class ExportGradebookHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    IGradebookExporter exporter,
    TimeProvider clock) : IRequestHandler<ExportGradebookQuery, byte[]>
{
    public async Task<byte[]> Handle(ExportGradebookQuery request, CancellationToken ct)
    {
        var normalized = GradebookSnapshotLoader.Normalize(request.Options);
        var info = await GradebookSnapshotLoader.AuthorizeStaffAsync(reader, request.ClassId, request.Actor, request.Role, ct);
        var snapshot = await GradebookSnapshotLoader.LoadAsync(reader, assignmentSource, assessment, info, null, ct);
        return exporter.ExportClass(GradebookSnapshotLoader.BuildGradebook(snapshot, normalized, clock, paged: false));
    }
}
