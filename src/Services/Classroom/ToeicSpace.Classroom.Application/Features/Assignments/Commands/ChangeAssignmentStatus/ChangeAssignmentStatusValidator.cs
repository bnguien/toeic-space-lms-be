namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.ChangeAssignmentStatus;

public sealed class ChangeAssignmentStatusValidator : AbstractValidator<ChangeAssignmentStatusCommand>
{
    public ChangeAssignmentStatusValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}
