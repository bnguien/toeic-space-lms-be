namespace ToeicSpace.Classroom.Application.Features.Classes.Commands.SetClassPaused;

public sealed class SetClassPausedValidator : AbstractValidator<SetClassPausedCommand>
{
    public SetClassPausedValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
