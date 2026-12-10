namespace ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeacherClassSummaries;

public sealed class GetTeacherClassSummariesValidator : AbstractValidator<GetTeacherClassSummariesQuery>
{
    public GetTeacherClassSummariesValidator() => RuleFor(x => x.TeacherId).NotEmpty();
}
