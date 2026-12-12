using ToeicSpace.Identity.Application.Features.Registration.Commands.Register;
using ToeicSpace.Identity.Application.Services;


namespace ToeicSpace.Identity.Application.Features.Users.Commands.CreateUser;

public sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(command => command.FullName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(command => command.Email)
            .NotEmpty()
            .MaximumLength(254)
            .EmailAddress();

        RuleFor(command => command.Phone)
            .Must(IdentityNormalizer.IsValidPhone)
            .WithMessage("Phone must be a valid Vietnamese mobile phone number.");

        RuleFor(command => command.Role)
            .Must(role => UserAdministrationRules.TryParseRole(role, out var parsed) && parsed != ToeicSpace.Identity.Domain.Enums.UserRole.Admin)
            .WithMessage("Role must be User or Teacher.");
    }
}
