namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.DeleteAssignment;

public sealed class DeleteAssignmentValidator : AbstractValidator<DeleteAssignmentCommand>
{
    public DeleteAssignmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
