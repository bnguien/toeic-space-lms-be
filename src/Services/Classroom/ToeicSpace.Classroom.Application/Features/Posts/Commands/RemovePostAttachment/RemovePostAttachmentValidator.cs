namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostAttachment;

public sealed class RemovePostAttachmentValidator : AbstractValidator<RemovePostAttachmentCommand>
{
    public RemovePostAttachmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.AttachmentId).NotEmpty();
    }
}
