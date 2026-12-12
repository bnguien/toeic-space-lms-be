using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;

public sealed class CreateAssignmentValidator : AbstractValidator<CreateAssignmentCommand>
{
    public CreateAssignmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassAssignment.TitleMaxLength);
        RuleFor(x => x.Instructions).MaximumLength(ClassAssignment.InstructionsMaxLength);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.SourceId).Must(id => id.HasValue && id != Guid.Empty).When(x => x.Kind == AssignmentKind.Test);
        RuleFor(x => x.Practice).NotNull().When(x => x.Kind == AssignmentKind.PracticeSet);
        RuleFor(x => x.Practice!).SetValidator(new PracticeDrawValidator())
            .When(x => x.Kind == AssignmentKind.PracticeSet && x.Practice is not null);
        RuleFor(x => x.MaxScore).InclusiveBetween(0.01m, 10000m).PrecisionScale(7, 2, false)
            .When(x => x.MaxScore is not null);
        RuleFor(x => x.MaxAttempts).GreaterThan(0);
        RuleFor(x => x.AvailableFrom).NotEmpty();
        RuleFor(x => x.DueAt).GreaterThan(x => x.AvailableFrom).When(x => x.DueAt is not null)
            .WithMessage("Due date must be after the available date.");
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class PracticeDrawValidator : AbstractValidator<PracticeDrawInput>
{
    public PracticeDrawValidator()
    {
        RuleFor(x => x.Part).InclusiveBetween(1, 7);
        RuleFor(x => x.Count).InclusiveBetween(PracticeDrawInput.MinCount, PracticeDrawInput.MaxCount);
        RuleFor(x => x.Levels)
            .Must(levels => levels is null || (levels.All(level => level is >= 1 and <= 5)
                                               && levels.Distinct().Count() == levels.Count))
            .WithMessage("Levels must be distinct values from 1 to 5.");
    }
}
