using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;

/// <summary>Returns a classroom navigation URL. The attempt itself is opened by the authorized POST.</summary>
public sealed class GetAssignmentLaunchUrlHandler(StudentAssignmentAccess access)
    : IRequestHandler<GetAssignmentLaunchUrlQuery, AssignmentLaunchDto>
{
    public async Task<AssignmentLaunchDto> Handle(GetAssignmentLaunchUrlQuery request, CancellationToken ct)
    {
        var (assignment, isOpen) = await access.GetAsync(request.StudentId, request.ClassId, request.AssignmentId, ct);
        if (assignment.Kind == ToeicSpace.Classroom.Domain.Enums.AssignmentKind.FileAssignment)
            throw new ClassRuleException("assignment_requires_file_submission", "Use the file submission workflow.", 409);
        access.EnsureNotClosed(assignment);
        if (!isOpen)
            throw new ClassRuleException("assignment_not_open", "This assignment is not open yet.", 409);

        return new AssignmentLaunchDto($"/my-classes/{request.ClassId:D}?assignmentId={assignment.Id:D}");
    }
}
