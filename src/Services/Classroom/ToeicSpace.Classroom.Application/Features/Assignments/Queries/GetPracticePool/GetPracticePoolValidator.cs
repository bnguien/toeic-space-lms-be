using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetPracticePool;

public sealed class GetPracticePoolValidator : AbstractValidator<GetPracticePoolQuery>
{
    public GetPracticePoolValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => new PracticeDrawInput(x.Part, x.Levels, PracticeDrawInput.MinCount))
            .SetValidator(new PracticeDrawValidator())
            .OverridePropertyName("query");
    }
}
