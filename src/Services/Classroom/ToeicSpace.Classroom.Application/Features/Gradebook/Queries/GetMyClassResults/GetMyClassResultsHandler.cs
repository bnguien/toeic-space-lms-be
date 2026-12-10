using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;

/// <summary>Student self-service. The student id comes from the token; unpublished scores never leave the server.</summary>
public sealed class GetMyClassResultsHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    TimeProvider clock) : IRequestHandler<GetMyClassResultsQuery, StudentProgressDto>
{
    public async Task<StudentProgressDto> Handle(GetMyClassResultsQuery request, CancellationToken ct)
    {
        var info = await reader.GetClassAsync(request.ClassId, ct);
        if (info is null || info.Status == ClassStatus.Deleted || !await reader.HasEnrollmentAsync(request.ClassId, request.StudentId, ct))
            throw GradebookSnapshotLoader.NotFound();
        var snapshot = await GradebookSnapshotLoader.LoadAsync(reader, assignmentSource, assessment, info, request.StudentId, ct);
        return await GradebookSnapshotLoader.BuildProgressAsync(reader, clock, snapshot, request.StudentId, studentView: true, ct);
    }
}
