namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.GetClassPosts;

public sealed class GetClassPostsValidator : AbstractValidator<GetClassPostsQuery>
{
    public GetClassPostsValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Page).InclusiveBetween(1, 1000000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
