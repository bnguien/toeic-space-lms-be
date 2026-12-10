using ToeicSpace.Assessment.Application.Services.Attempts;

namespace ToeicSpace.Assessment.Application.Features.PracticeSets.Commands.DrawPracticeSet;

public sealed class DrawPracticeSetValidator : AbstractValidator<DrawPracticeSetCommand>
{
    public DrawPracticeSetValidator()
    {
        RuleFor(command => command.Title).NotEmpty().MaximumLength(255);
        RuleFor(command => command.Part).IsInEnum();
        RuleFor(command => command.Count)
            .InclusiveBetween(PracticeSelectionPlanner.MinimumCount, PracticeSelectionPlanner.MaximumCount);
        RuleFor(command => command.Levels).MustBeLevels();
        RuleFor(command => command.ExcludeSetIds).MustBeExcludedSets();
    }
}

internal static class PracticeDrawRules
{
    public const int MaxExcludedSets = 1000;

    public static IRuleBuilderOptions<T, IReadOnlyList<int>?> MustBeLevels<T>(
        this IRuleBuilder<T, IReadOnlyList<int>?> rule)
        => rule.Must(levels => levels is null || (levels.All(level => level is >= 1 and <= 5)
                && levels.Distinct().Count() == levels.Count))
            .WithMessage("Levels must be distinct values from 1 to 5.");

    public static IRuleBuilderOptions<T, IReadOnlyList<Guid>?> MustBeExcludedSets<T>(
        this IRuleBuilder<T, IReadOnlyList<Guid>?> rule)
        => rule.Must(ids => ids is null || (ids.Count <= MaxExcludedSets && !ids.Contains(Guid.Empty)))
            .WithMessage($"At most {MaxExcludedSets} non-empty practice set IDs can be excluded.");
}
