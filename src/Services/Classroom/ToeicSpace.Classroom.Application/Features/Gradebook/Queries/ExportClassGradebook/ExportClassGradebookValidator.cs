using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportClassGradebook;

public sealed class ExportClassGradebookValidator : AbstractValidator<ExportClassGradebookQuery>
{
    public ExportClassGradebookValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Actor).NotEmpty();
        RuleFor(x => x.Options).NotNull();
        When(x => x.Options is not null, () =>
        {
            RuleFor(x => x.Options.Filter)
                .Must(f => f is null || GradebookQueryOptions.Filters.Contains(f))
                .WithMessage($"Allowed values: {string.Join(", ", GradebookQueryOptions.Filters)}.");

            RuleFor(x => x.Options.Sort)
                .Must(s => s is null || GradebookQueryOptions.Sorts.Contains(s))
                .WithMessage($"Allowed values: {string.Join(", ", GradebookQueryOptions.Sorts)}.");
        });
    }
}
