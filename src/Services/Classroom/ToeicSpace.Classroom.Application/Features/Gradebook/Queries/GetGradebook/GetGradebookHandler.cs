using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetGradebook;

public sealed class GetGradebookHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    TimeProvider clock) : IRequestHandler<GetGradebookQuery, GradebookDto>
{
    public async Task<GradebookDto> Handle(GetGradebookQuery request, CancellationToken ct)
    {
        var normalized = GradebookSnapshotLoader.Normalize(request.Options);
        var info = await GradebookSnapshotLoader.AuthorizeStaffAsync(reader, request.ClassId, request.Actor, request.Role, ct);
        var snapshot = await GradebookSnapshotLoader.LoadAsync(reader, assignmentSource, assessment, info, null, ct);
        return GradebookSnapshotLoader.BuildGradebook(snapshot, normalized, clock, paged: true);
    }
}
