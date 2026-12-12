namespace ToeicSpace.Identity.Application.Interfaces.Security;

public interface IAccountActivation
{
    Task<bool> SendAsync(Guid userId, CancellationToken ct);
    Task<string> BeginFirstLoginAsync(Guid userId, string verifiedPasswordHash, CancellationToken ct);
    Task CompleteAsync(string token, string password, CancellationToken ct);
}
