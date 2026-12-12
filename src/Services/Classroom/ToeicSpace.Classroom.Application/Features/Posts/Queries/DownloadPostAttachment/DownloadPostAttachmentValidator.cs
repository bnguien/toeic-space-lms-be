namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.DownloadPostAttachment;

public sealed class DownloadPostAttachmentValidator : AbstractValidator<DownloadPostAttachmentQuery>
{
    public DownloadPostAttachmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.AttachmentId).NotEmpty();
    }
}
