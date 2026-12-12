using ToeicSpace.Identity.Application.Interfaces.Security;

namespace ToeicSpace.Identity.Application.Features.Users.Commands.ResendActivation;

public sealed class ResendActivationHandler(IAccountActivation activation) : IRequestHandler<ResendActivationCommand, bool>
{
    public Task<bool> Handle(ResendActivationCommand request, CancellationToken ct)
        => activation.SendAsync(request.UserId, ct);
}
