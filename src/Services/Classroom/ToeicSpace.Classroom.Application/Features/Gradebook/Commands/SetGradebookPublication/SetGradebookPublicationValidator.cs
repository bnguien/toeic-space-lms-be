namespace ToeicSpace.Classroom.Application.Features.Gradebook.Commands.SetGradebookPublication;

public sealed class SetGradebookPublicationValidator : AbstractValidator<SetGradebookPublicationCommand>
{
    public SetGradebookPublicationValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.Actor).NotEmpty();
    }
}
