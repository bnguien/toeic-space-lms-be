namespace ToeicSpace.Identity.Application.Features.Users.Commands.ActivateAccount;

public sealed record ActivateAccountCommand(string Token, string NewPassword, string ConfirmPassword) : IRequest;
