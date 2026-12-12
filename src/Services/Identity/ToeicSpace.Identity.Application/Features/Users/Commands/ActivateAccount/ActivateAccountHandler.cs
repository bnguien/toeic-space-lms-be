using ToeicSpace.Identity.Application.Interfaces.Security;

namespace ToeicSpace.Identity.Application.Features.Users.Commands.ActivateAccount;

public sealed class ActivateAccountHandler(IAccountActivation activation) : IRequestHandler<ActivateAccountCommand>
{
    public Task Handle(ActivateAccountCommand request, CancellationToken ct)
        => activation.CompleteAsync(request.Token, request.NewPassword, ct);
}
