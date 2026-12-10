namespace ToeicSpace.Assessment.Application.Features.Gradebook.Queries.GetGradebookAttempts;

public sealed class GetGradebookAttemptsValidator : AbstractValidator<GetGradebookAttemptsQuery>
{
    public const int MaxUsers = 500;
    public const int MaxSources = 200;

    public GetGradebookAttemptsValidator()
    {
        RuleFor(x => x.UserIds)
            .NotNull()
            .Must(ids => ids is { Length: > 0 and <= MaxUsers })
            .WithMessage($"UserIds must contain 1-{MaxUsers} ids.");

        RuleFor(x => x.Sources)
            .NotNull()
            .Must(sources => sources is { Length: > 0 and <= MaxSources })
            .WithMessage($"Sources must contain 1-{MaxSources} items.");

        RuleForEach(x => x.Sources)
            .ChildRules(source => source.RuleFor(r => r.Kind).IsInEnum());

        RuleFor(x => x)
            .Must(r => r.From is null || r.To is null || r.From <= r.To)
            .WithMessage("From must not be after To.");
    }
}
