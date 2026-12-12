namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePost;

public sealed class DeletePostValidator : AbstractValidator<DeletePostCommand>
{
    public DeletePostValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
    }
}
