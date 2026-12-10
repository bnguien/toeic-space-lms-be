using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetClassGradebook;

public sealed class GetClassGradebookHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    TimeProvider clock) : IRequestHandler<GetClassGradebookQuery, GradebookDto>
{
    public async Task<GradebookDto> Handle(GetClassGradebookQuery request, CancellationToken ct)
    {
        var normalized = GradebookSnapshotLoader.Normalize(request.Options);
        var info = await GradebookSnapshotLoader.AuthorizeStaffAsync(reader, request.ClassId, request.Actor, request.Role, ct);
        var snapshot = await GradebookSnapshotLoader.LoadAsync(reader, assignmentSource, assessment, info, null, ct);
        return GradebookSnapshotLoader.BuildGradebook(snapshot, normalized, clock, paged: true);
    }
}
