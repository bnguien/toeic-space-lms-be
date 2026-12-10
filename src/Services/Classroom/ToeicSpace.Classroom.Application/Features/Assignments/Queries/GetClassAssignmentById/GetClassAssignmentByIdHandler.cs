using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Mappings;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignmentById;

public sealed class GetClassAssignmentByIdHandler(ClassAccessService access, IClassAssignmentRepository assignments)
    : IRequestHandler<GetClassAssignmentByIdQuery, ClassAssignmentDto>
{
    public async Task<ClassAssignmentDto> Handle(GetClassAssignmentByIdQuery request, CancellationToken ct)
    {
        await access.EnsureStaffAsync(request.ClassId, request.ActorId, request.IsAdmin, ct);
        var entity = await assignments.GetAsync(request.ClassId, request.AssignmentId, false, ct)
            ?? throw ClassRuleException.AssignmentNotFound();
        return entity.ToDto();
    }
}
