namespace ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeachingStats;

public sealed class GetTeachingStatsValidator : AbstractValidator<GetTeachingStatsQuery>
{
    public GetTeachingStatsValidator()
    {
        RuleFor(x => x.TeacherId).NotEmpty();
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From < x.To)
            .WithName("to").WithMessage("To must be after From.");
    }
}
