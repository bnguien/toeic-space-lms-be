namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePostReply;

public sealed class DeletePostReplyValidator : AbstractValidator<DeletePostReplyCommand>
{
    public DeletePostReplyValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.ReplyId).NotEmpty();
    }
}
