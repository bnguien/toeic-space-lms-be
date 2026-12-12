using ToeicSpace.Classroom.Application.Services;
namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReply;

public sealed class UpdatePostReplyValidator : AbstractValidator<UpdatePostReplyCommand>
{
    public UpdatePostReplyValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.ReplyId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(3000).Must(PostRules.Plain);
    }
}
