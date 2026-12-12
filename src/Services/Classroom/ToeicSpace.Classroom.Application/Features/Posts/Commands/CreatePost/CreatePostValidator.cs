using ToeicSpace.Classroom.Application.Services;
namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePost;

public sealed class CreatePostValidator : AbstractValidator<CreatePostCommand>
{
    public CreatePostValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Title).MaximumLength(200).Must(PostRules.Plain);
        RuleFor(x => x.Content).MaximumLength(10000).Must(PostRules.Plain);
        RuleFor(x => x.PostType).NotEmpty();
        RuleFor(x => x.AttachmentIds).Must(ids => ids == null || ids.Length <= 10 && ids.Distinct().Count() == ids.Length);
    }
}
