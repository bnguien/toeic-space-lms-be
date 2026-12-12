namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostDetail;

public sealed class GetPostDetailValidator : AbstractValidator<GetPostDetailQuery>
{
    public GetPostDetailValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
    }
}
