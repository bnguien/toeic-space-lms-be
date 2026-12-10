using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetStudentProgress;

public sealed class GetStudentProgressHandler(
    IGradebookDataReader reader,
    IClassAssignmentSource assignmentSource,
    IAssessmentResultsClient assessment,
    TimeProvider clock) : IRequestHandler<GetStudentProgressQuery, StudentProgressDto>
{
    public async Task<StudentProgressDto> Handle(GetStudentProgressQuery request, CancellationToken ct)
    {
        var info = await GradebookSnapshotLoader.AuthorizeStaffAsync(reader, request.ClassId, request.Actor, request.Role, ct);
        var roster = await reader.GetRosterAsync(request.ClassId, ct);
        if (roster.All(s => s.StudentId != request.StudentId)) throw GradebookSnapshotLoader.NotFound();
        var snapshot = await GradebookSnapshotLoader.LoadAsync(reader, assignmentSource, assessment, info, request.StudentId, ct);
        return await GradebookSnapshotLoader.BuildProgressAsync(reader, clock, snapshot, request.StudentId, studentView: false, ct);
    }
}
