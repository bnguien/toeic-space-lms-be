namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignmentById;

public sealed class GetClassAssignmentByIdValidator : AbstractValidator<GetClassAssignmentByIdQuery>
{
    public GetClassAssignmentByIdValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
