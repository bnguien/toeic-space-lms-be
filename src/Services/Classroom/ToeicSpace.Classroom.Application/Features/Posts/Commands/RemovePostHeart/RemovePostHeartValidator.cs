namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostHeart;

public sealed class RemovePostHeartValidator : AbstractValidator<RemovePostHeartCommand>
{
    public RemovePostHeartValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
    }
}
