namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.SetPostPin;

public sealed class SetPostPinValidator : AbstractValidator<SetPostPinCommand>
{
    public SetPostPinValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
    }
}
