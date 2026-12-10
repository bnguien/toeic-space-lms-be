namespace ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetAssignmentPublication;

public sealed class SetAssignmentPublicationValidator : AbstractValidator<SetAssignmentPublicationCommand>
{
    public SetAssignmentPublicationValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.Actor).NotEmpty();
    }
}
