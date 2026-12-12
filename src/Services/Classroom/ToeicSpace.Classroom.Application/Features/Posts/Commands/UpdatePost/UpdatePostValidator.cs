using ToeicSpace.Classroom.Application.Services;
namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePost;

public sealed class UpdatePostValidator : AbstractValidator<UpdatePostCommand>
{
    public UpdatePostValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.Title).MaximumLength(200).Must(PostRules.Plain);
        RuleFor(x => x.Content).MaximumLength(10000).Must(PostRules.Plain);
    }
}
