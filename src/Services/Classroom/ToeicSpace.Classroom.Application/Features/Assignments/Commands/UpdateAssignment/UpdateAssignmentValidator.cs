using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.UpdateAssignment;

public sealed class UpdateAssignmentValidator : AbstractValidator<UpdateAssignmentCommand>
{
    public UpdateAssignmentValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassAssignment.TitleMaxLength);
        RuleFor(x => x.Instructions).MaximumLength(ClassAssignment.InstructionsMaxLength);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.SourceId).Must(id => id.HasValue && id != Guid.Empty).When(x => x.Kind != ToeicSpace.Classroom.Domain.Enums.AssignmentKind.FileAssignment);
        RuleFor(x => x.MaxScore).InclusiveBetween(0.01m, 10000m).PrecisionScale(7, 2, false)
            .When(x => x.MaxScore is not null);
        RuleFor(x => x.MaxAttempts).GreaterThan(0);
        RuleFor(x => x.AvailableFrom).NotEmpty();
        RuleFor(x => x.DueAt).GreaterThan(x => x.AvailableFrom).When(x => x.DueAt is not null)
            .WithMessage("Due date must be after the available date.");
    }
}
