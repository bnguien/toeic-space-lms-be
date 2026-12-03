namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;

public sealed class GetAssignmentLaunchUrlValidator : AbstractValidator<GetAssignmentLaunchUrlQuery>
{
    public GetAssignmentLaunchUrlValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
    }
}
