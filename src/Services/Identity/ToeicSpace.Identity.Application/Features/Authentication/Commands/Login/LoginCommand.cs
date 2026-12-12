using ToeicSpace.Identity.Application.Models;

namespace ToeicSpace.Identity.Application.Features.Authentication.Commands.Login;

public sealed record LoginCommand(
    string Email,
    string Password) : IRequest<LoginResult>
{
    // Keep the password out of logs if the command is ever serialized or printed.
    public override string ToString() => $"{nameof(LoginCommand)} {{ Email = {Email} }}";
}

public abstract record LoginResult;
public sealed record SignedIn(AuthSession Session) : LoginResult;
public sealed record FirstLoginRequired(string Token) : LoginResult
{
    public override string ToString() => nameof(FirstLoginRequired);
}
