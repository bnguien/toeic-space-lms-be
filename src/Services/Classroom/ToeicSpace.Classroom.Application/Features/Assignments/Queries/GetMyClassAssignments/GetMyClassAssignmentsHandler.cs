using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Features.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;

public sealed class GetMyClassAssignmentsHandler(
    ClassAccessService access,
    IClassAssignmentRepository assignments,
    IAssessmentResultsClient assessment,
    IAssignmentWorkRepository work,
    TimeProvider clock) : IRequestHandler<GetMyClassAssignmentsQuery, IReadOnlyList<StudentAssignmentDto>>
{
    public async Task<IReadOnlyList<StudentAssignmentDto>> Handle(GetMyClassAssignmentsQuery request, CancellationToken ct)
    {
        await access.EnsureStudentAsync(request.ClassId, request.StudentId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var items = await assignments.ListAsync(request.ClassId, true, ct);
        if (items.Count == 0) return [];

        var assessmentSources = items.Where(x => x.SourceId.HasValue)
            .Select(x => new GradebookSourceRef(x.Kind, x.SourceId!.Value, x.Id)).ToArray();
        var fileIds = items.Where(x => x.Kind == ToeicSpace.Classroom.Domain.Enums.AssignmentKind.FileAssignment)
            .Select(x => x.Id).ToArray();
        var attempts = assessmentSources.Length == 0 ? [] :
            await assessment.GetAttemptsAsync([request.StudentId], assessmentSources, ct);
        IReadOnlySet<Guid> submitted = fileIds.Length == 0 ? new HashSet<Guid>() :
            await work.FindSubmittersAsync(fileIds, request.StudentId, ct);
        return items.Select(x => x.ToStudentDto(now, submitted.Contains(x.Id)
            || GradebookCalculator.AttemptsFor(x.ToGradebookRef(), request.StudentId, attempts).Count > 0)).ToArray();
    }
}
