namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.AddPostHeart;

public sealed class AddPostHeartValidator : AbstractValidator<AddPostHeartCommand>
{
    public AddPostHeartValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
    }
}
