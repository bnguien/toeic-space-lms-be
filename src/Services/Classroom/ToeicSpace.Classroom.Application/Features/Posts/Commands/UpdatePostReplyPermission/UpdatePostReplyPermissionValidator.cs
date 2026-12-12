namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReplyPermission;

public sealed class UpdatePostReplyPermissionValidator : AbstractValidator<UpdatePostReplyPermissionCommand>
{
    public UpdatePostReplyPermissionValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
    }
}
