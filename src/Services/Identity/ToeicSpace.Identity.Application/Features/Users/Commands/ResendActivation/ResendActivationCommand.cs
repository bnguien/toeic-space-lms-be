namespace ToeicSpace.Identity.Application.Features.Users.Commands.ResendActivation;

public sealed record ResendActivationCommand(Guid UserId) : IRequest<bool>;
