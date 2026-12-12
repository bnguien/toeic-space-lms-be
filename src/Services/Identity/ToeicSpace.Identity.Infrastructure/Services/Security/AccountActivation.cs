using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Interfaces.Security;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;
using ToeicSpace.Identity.Infrastructure.Persistence;
using ToeicSpace.Identity.Infrastructure.Services.Email;

namespace ToeicSpace.Identity.Infrastructure.Services.Security;

public sealed class AccountActivation(IdentityDbContext db, IUserRepository users, IRefreshTokenGenerator tokens,
    IPasswordHasher passwords, IEmailSender mail, IConfiguration config,
    TimeProvider clock, ILogger<AccountActivation> logger, EmailTemplateRenderer templateRenderer) : IAccountActivation
{
    public async Task<bool> SendAsync(Guid userId, CancellationToken ct)
    {
        var hours = config.GetValue("Activation:LifetimeHours", 24);
        if (hours <= 0) throw new InvalidOperationException("Invalid activation lifetime.");
        var secret = tokens.Generate();
        var user = await users.ExecuteInSerializableTransactionAsync(async tx =>
        {
            var account = await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.DeletedAt == null
                && x.Status == UserStatus.PendingActivation, tx) ?? throw AppException.Conflict("Account is not pending activation.");
            var now = clock.GetUtcNow().UtcDateTime;
            var issued = db.UserTokens.Where(x => x.UserId == userId &&
                (x.Type == TokenType.InitialTemporaryPassword || x.Type == TokenType.ReissuedTemporaryPassword));
            if (await issued.AnyAsync(x => x.CreatedAt > now.AddMinutes(-1), tx) ||
                await issued.CountAsync(x => x.Type == TokenType.ReissuedTemporaryPassword && x.CreatedAt > now.AddDays(-1), tx) >= 5)
                throw AppException.TooManyRequests("Temporary password reissue limit reached.");

            var isReissue = await issued.AnyAsync(tx) ||
                await db.UserTokens.AnyAsync(x => x.UserId == userId && x.Type == TokenType.Activation, tx);
            var superseded = await db.UserTokens.Where(x => x.UserId == userId && !x.IsRevoked &&
                (x.Type == TokenType.FirstLogin || x.Type == TokenType.Activation ||
                 x.Type == TokenType.InitialTemporaryPassword || x.Type == TokenType.ReissuedTemporaryPassword))
                .ToListAsync(tx);
            foreach (var row in superseded) row.IsRevoked = true;
            account.PasswordHash = passwords.Hash(secret);
            db.UserTokens.Add(new UserToken { Id = Guid.NewGuid(), UserId = userId,
                Type = isReissue ? TokenType.ReissuedTemporaryPassword : TokenType.InitialTemporaryPassword,
                CreatedAt = now, ExpiresAt = now.AddHours(hours), TokenHash = account.PasswordHash });
            await db.SaveChangesAsync(tx);
            return account;
        }, ct);
        try
        {
            const string defaultLoginUrl = "http://localhost:15173/login";
            var configuredLoginUrl = config["Activation:LoginUrl"];
            var loginUrl = Uri.TryCreate(configuredLoginUrl, UriKind.Absolute, out var loginUri) &&
                loginUri.Scheme is "http" or "https" ? loginUri.AbsoluteUri : defaultLoginUrl;
            var supportEmail = config["Smtp:SupportEmail"];
            var body = await templateRenderer.RenderAccountActivationEmailAsync(
                user.FullName, secret, hours, loginUrl,
                string.IsNullOrWhiteSpace(supportEmail) ? new SmtpOptions().SupportEmail : supportEmail, ct);
            await mail.SendAsync(user.Email, "Kích hoạt tài khoản TOEICSpace", body, ct);
            return true;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Activation email delivery failed for account {UserId}", userId);
            return false;
        }
    }

    public Task<string> BeginFirstLoginAsync(Guid userId, string verifiedPasswordHash, CancellationToken ct)
        => users.ExecuteInSerializableTransactionAsync(async tx =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var credential = await db.UserTokens.AsNoTracking().SingleOrDefaultAsync(x =>
                x.UserId == userId && x.TokenHash == verifiedPasswordHash && !x.IsRevoked &&
                (x.Type == TokenType.InitialTemporaryPassword || x.Type == TokenType.ReissuedTemporaryPassword) &&
                x.User.Status == UserStatus.PendingActivation && x.User.DeletedAt == null, tx);
            if (credential == null)
                throw AppException.Unauthenticated("Invalid temporary password.", ErrorCodes.InvalidCredentials);
            if (credential.ExpiresAt <= now)
                throw AppException.Validation("Temporary password expired.", ErrorCodes.TokenExpired);

            var token = tokens.Generate();
            var expiresAt = now.AddMinutes(10);
            db.UserTokens.Add(new UserToken { Id = Guid.NewGuid(), UserId = userId, Type = TokenType.FirstLogin,
                TokenHash = tokens.Hash(token), CreatedAt = now,
                ExpiresAt = expiresAt < credential.ExpiresAt ? expiresAt : credential.ExpiresAt });
            await db.SaveChangesAsync(tx);
            return token;
        }, ct);

    public Task CompleteAsync(string token, string password, CancellationToken ct)
        => users.ExecuteInSerializableTransactionAsync(async tx =>
        {
            var digest = tokens.Hash(token);
            var grant = await db.UserTokens.Include(x => x.User).SingleOrDefaultAsync(x =>
                x.TokenHash == digest && x.Type == TokenType.FirstLogin, tx);
            if (grant?.UsedAt != null) throw AppException.Conflict("First-login token already used.", "TOKEN_USED");
            if (grant == null || grant.IsRevoked || grant.User.DeletedAt != null || grant.User.Status != UserStatus.PendingActivation)
                throw AppException.Validation("Invalid first-login token.", ErrorCodes.TokenInvalid);
            var now = clock.GetUtcNow().UtcDateTime;
            if (grant.ExpiresAt <= now) throw AppException.Validation("First-login token expired.", ErrorCodes.TokenExpired);
            if (passwords.Verify(password, grant.User.PasswordHash))
                throw AppException.Validation("Choose a password different from the temporary password.", "PASSWORD_UNCHANGED");
            grant.User.PasswordHash = passwords.Hash(password);
            grant.User.EmailVerifiedAt = now;
            grant.User.Status = UserStatus.Active;
            grant.UsedAt = now;
            grant.IsRevoked = true;
            await db.SaveChangesAsync(tx);
            return true;
        }, ct);
}
