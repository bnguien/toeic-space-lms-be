namespace ToeicSpace.Classroom.Application.Features.Gradebook.Queries.GetStudentProgress;

public sealed class GetStudentProgressValidator : AbstractValidator<GetStudentProgressQuery>
{
    public GetStudentProgressValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Actor).NotEmpty();
    }
}
