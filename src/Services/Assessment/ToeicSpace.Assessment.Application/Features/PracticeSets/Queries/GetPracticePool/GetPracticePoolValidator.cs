using ToeicSpace.Assessment.Application.Features.PracticeSets.Commands.DrawPracticeSet;

namespace ToeicSpace.Assessment.Application.Features.PracticeSets.Queries.GetPracticePool;

public sealed class GetPracticePoolValidator : AbstractValidator<GetPracticePoolQuery>
{
    public GetPracticePoolValidator()
    {
        RuleFor(query => query.Part).IsInEnum();
        RuleFor(query => query.Levels).MustBeLevels();
        RuleFor(query => query.ExcludeSetIds).MustBeExcludedSets();
    }
}
