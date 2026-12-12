using ToeicSpace.Classroom.Application.Services;
namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePostReply;

public sealed class CreatePostReplyValidator : AbstractValidator<CreatePostReplyCommand>
{
    public CreatePostReplyValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(3000).Must(PostRules.Plain);
    }
}
