using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetPracticePool;

public sealed class GetPracticePoolHandler(
    ClassAccessService access,
    IClassAssignmentRepository assignments,
    IAssessmentCatalogClient catalog) : IRequestHandler<GetPracticePoolQuery, PracticePoolDto>
{
    public async Task<PracticePoolDto> Handle(GetPracticePoolQuery request, CancellationToken ct)
    {
        await access.EnsureStaffAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var used = await AssignmentSource.UsedPracticeSetsAsync(assignments, request.ClassId, ct);
        return await catalog.GetPracticePoolAsync(request.Part, request.Levels, used, ct);
    }
}
