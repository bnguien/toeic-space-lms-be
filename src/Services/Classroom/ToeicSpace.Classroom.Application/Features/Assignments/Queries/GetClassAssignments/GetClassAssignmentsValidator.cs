namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignments;

public sealed class GetClassAssignmentsValidator : AbstractValidator<GetClassAssignmentsQuery>
{
    public GetClassAssignmentsValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
