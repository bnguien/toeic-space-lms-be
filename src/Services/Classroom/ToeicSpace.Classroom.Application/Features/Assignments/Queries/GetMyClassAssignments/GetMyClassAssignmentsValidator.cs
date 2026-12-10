namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;

public sealed class GetMyClassAssignmentsValidator : AbstractValidator<GetMyClassAssignmentsQuery>
{
    public GetMyClassAssignmentsValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.ClassId).NotEmpty();
    }
}
