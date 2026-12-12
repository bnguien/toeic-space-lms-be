namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UploadPostAttachment;

public sealed class UploadPostAttachmentValidator : AbstractValidator<UploadPostAttachmentCommand>
{
    public UploadPostAttachmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.SizeBytes).InclusiveBetween(1L, 52428800L);
    }
}
