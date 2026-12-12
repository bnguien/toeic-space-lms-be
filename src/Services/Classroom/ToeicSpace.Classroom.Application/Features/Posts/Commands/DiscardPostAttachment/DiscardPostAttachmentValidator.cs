namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DiscardPostAttachment;

public sealed class DiscardPostAttachmentValidator : AbstractValidator<DiscardPostAttachmentCommand>
{
    public DiscardPostAttachmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AttachmentId).NotEmpty();
    }
}
