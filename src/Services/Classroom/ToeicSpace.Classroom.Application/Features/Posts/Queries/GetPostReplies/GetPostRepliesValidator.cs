namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostReplies;

public sealed class GetPostRepliesValidator : AbstractValidator<GetPostRepliesQuery>
{
    public GetPostRepliesValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.Page).InclusiveBetween(1, 1000000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
