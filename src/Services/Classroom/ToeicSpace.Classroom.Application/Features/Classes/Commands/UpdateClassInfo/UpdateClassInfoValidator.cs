namespace ToeicSpace.Classroom.Application.Features.Classes.Commands.UpdateClassInfo;

public sealed class UpdateClassInfoValidator : AbstractValidator<UpdateClassInfoCommand>
{
    public UpdateClassInfoValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}
