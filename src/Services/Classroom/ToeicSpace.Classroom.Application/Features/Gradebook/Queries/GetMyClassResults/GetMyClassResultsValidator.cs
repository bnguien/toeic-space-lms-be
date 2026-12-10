namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetMyClassResults;

public sealed class GetMyClassResultsValidator : AbstractValidator<GetMyClassResultsQuery>
{
    public GetMyClassResultsValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
    }
}
