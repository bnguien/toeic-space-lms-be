using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;

public sealed class GetMyClassAssignmentsHandler(
    ClassAccessService access,
    IClassAssignmentRepository assignments,
    TimeProvider clock) : IRequestHandler<GetMyClassAssignmentsQuery, IReadOnlyList<StudentAssignmentDto>>
{
    public async Task<IReadOnlyList<StudentAssignmentDto>> Handle(GetMyClassAssignmentsQuery request, CancellationToken ct)
    {
        await access.EnsureStudentAsync(request.ClassId, request.StudentId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var items = await assignments.ListAsync(request.ClassId, true, ct);
        return items.Select(x => x.ToStudentDto(now)).ToArray();
    }
}
