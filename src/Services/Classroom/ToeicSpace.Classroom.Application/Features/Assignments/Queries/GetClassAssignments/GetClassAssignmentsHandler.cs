using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignments;

public sealed class GetClassAssignmentsHandler(ClassAccessService access, IClassAssignmentRepository assignments)
    : IRequestHandler<GetClassAssignmentsQuery, IReadOnlyList<ClassAssignmentDto>>
{
    public async Task<IReadOnlyList<ClassAssignmentDto>> Handle(GetClassAssignmentsQuery request, CancellationToken ct)
    {
        await access.EnsureStaffAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var items = await assignments.ListAsync(request.ClassId, false, ct);
        return items.Select(x => x.ToDto()).ToArray();
    }
}
