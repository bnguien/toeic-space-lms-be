namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.ExportAdminClassReport;

public sealed class ExportAdminClassReportValidator : AbstractValidator<ExportAdminClassReportQuery>
{
    public ExportAdminClassReportValidator()
    {
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
        RuleFor(x => x.Sort)
            .Must(s => s is null || GradebookSnapshotLoader.ReportSorts.Contains(s))
            .WithMessage($"Allowed values: {string.Join(", ", GradebookSnapshotLoader.ReportSorts)}.");
    }
}
