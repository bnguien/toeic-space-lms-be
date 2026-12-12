using ToeicSpace.Identity.Application.Common.Validation;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Users.Commands.ActivateAccount;

public sealed class ActivateAccountValidator : AbstractValidator<ActivateAccountCommand>
{
    public ActivateAccountValidator()
    {
        RuleFor(command => command.Token).Cascade(CascadeMode.Stop)
            .Must(token => !string.IsNullOrEmpty(token))
            .WithMessage("The activation token is required.")
            .WithErrorCode(ErrorCodes.TokenInvalid)
            .MaximumLength(128)
            .WithMessage("The activation token must not exceed 128 characters.")
            .WithErrorCode(ErrorCodes.TokenInvalid);
        RuleFor(command => command.NewPassword).NewPassword();
        RuleFor(command => command.ConfirmPassword).NotEmpty().MaximumLength(128)
            .Equal(command => command.NewPassword).WithMessage("Passwords do not match.");
    }
}
