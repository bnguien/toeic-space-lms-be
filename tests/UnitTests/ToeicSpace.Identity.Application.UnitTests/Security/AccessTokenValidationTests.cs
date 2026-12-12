using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ToeicSpace.BuildingBlocks.Security.Extensions;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Identity.Application.Features.Authentication.Commands.Logout;
using ToeicSpace.Identity.Application.Features.Users.Commands.ChangeUserRole;
using ToeicSpace.Identity.Application.Features.Users.Commands.ChangeUserStatus;
using ToeicSpace.Identity.Application.UnitTests.Support;
using ToeicSpace.Identity.Application.UnitTests.Users;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;
using ToeicSpace.Identity.Infrastructure.Services.Security;

namespace ToeicSpace.Identity.Application.UnitTests.Security;

/// <summary>
/// Tokens issued by Identity must pass the validation every other service uses, and nothing else may.
/// </summary>
public sealed class AccessTokenValidationTests
{
    private static readonly User Admin = new()
    {
        Id = Guid.NewGuid(),
        Email = "admin@toeicspace.vn",
        FullName = "Admin",
        Role = UserRole.Admin
    };

    [Fact]
    public async Task Issued_token_is_accepted_with_only_the_public_key()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var token = context.AccessTokenIssuer.Issue(Admin, DateTimeOffset.UtcNow).Token;

        var result = await ValidateAsync(context, token);

        result.IsValid.Should().BeTrue(result.Exception?.Message);
        result.Claims["sub"].Should().Be(Admin.Id.ToString());
        result.Claims["role"].Should().Be("Admin");
        result.Claims.Should().NotContainKeys("email", "name");

        var header = new JsonWebToken(token);
        header.Alg.Should().Be("ES256");
        header.Typ.Should().Be("at+jwt");
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var token = context.AccessTokenIssuer.Issue(Admin, DateTimeOffset.UtcNow.AddMinutes(-11)).Token;

        (await ValidateAsync(context, token)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var forger = new JwtAccessTokenIssuer(new JwtOptions
        {
            Issuer = context.Issuer,
            Audience = context.Audience,
            PrivateKey = Convert.ToBase64String(otherKey.ExportPkcs8PrivateKey())
        });

        var token = forger.Issue(Admin, DateTimeOffset.UtcNow).Token;

        (await ValidateAsync(context, token)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Symmetric_token_signed_with_the_public_key_bytes_is_rejected()
    {
        await using var context = await IdentityTestContext.CreateAsync();

        // Classic algorithm-confusion attack: HS256 keyed with the public key.
        var token = CreateToken(
            context,
            new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(context.PublicKey)),
                SecurityAlgorithms.HmacSha256),
            AccessTokenDefaults.TokenType);

        (await ValidateAsync(context, token)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Token_with_another_type_is_rejected()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        using var key = ECDsa.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(context.PrivateKey), out _);

        var token = CreateToken(
            context,
            new SigningCredentials(new ECDsaSecurityKey(key), SecurityAlgorithms.EcdsaSha256),
            tokenType: "JWT");

        (await ValidateAsync(context, token)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Token_for_another_audience_is_rejected()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var token = context.AccessTokenIssuer.Issue(Admin, DateTimeOffset.UtcNow).Token;

        (await ValidateAsync(context, token, audience: "another-api")).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validating_services_refuse_a_configured_private_key()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var privatePem = "-----BEGIN PRIVATE KEY-----\n" + context.PrivateKey + "\n-----END PRIVATE KEY-----";

        var act = () => EcdsaKeyLoader.LoadPublicKey(privatePem, "Jwt:PublicKey");

        act.Should().Throw<InvalidOperationException>().WithMessage("*private key*");
    }

    [Fact]
    public void Missing_or_non_p256_keys_fail_at_startup()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);

        FluentActions.Invoking(() => EcdsaKeyLoader.LoadPublicKey("", "Jwt:PublicKey"))
            .Should().Throw<InvalidOperationException>().WithMessage("*not configured*");
        FluentActions.Invoking(() => EcdsaKeyLoader.LoadPublicKey(
                Convert.ToBase64String(p384.ExportSubjectPublicKeyInfo()),
                "Jwt:PublicKey"))
            .Should().Throw<InvalidOperationException>().WithMessage("*P-256*");
        FluentActions.Invoking(() => EcdsaKeyLoader.LoadPrivateKey("not-base64!", "Jwt:PrivateKey"))
            .Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Administrative_changes_revoke_refresh_but_existing_bearer_keeps_its_claims(bool suspend)
    {
        await using var context = await UserManagementTestContext.CreateAsync();
        context.Identity.Time.Now = DateTimeOffset.UtcNow;
        var administrator = await context.AddUserAsync("admin@example.org", UserRole.Admin);
        var teacher = await context.AddUserAsync("teacher@example.org", UserRole.Teacher);
        var session = await context.SignInAsync(teacher.Email);

        if (suspend)
        {
            await context.StatusHandler().Handle(
                new ChangeUserStatusCommand(administrator.Id, teacher.Id, "Suspended"), CancellationToken.None);
            await FluentActions.Awaiting(() => context.SignInAsync(teacher.Email)).Should().ThrowAsync<AppException>();
        }
        else
        {
            await context.RoleHandler().Handle(
                new ChangeUserRoleCommand(administrator.Id, teacher.Id, "User"), CancellationToken.None);
        }

        var oldBearer = await AuthenticateBearerAsync(context.Identity, session.AccessToken);
        oldBearer.Succeeded.Should().BeTrue();
        oldBearer.Principal!.IsInRole("Teacher").Should().BeTrue();
        var revoked = await FluentActions.Awaiting(() => context.RefreshAsync(session.RefreshToken))
            .Should().ThrowAsync<AppException>();
        revoked.Which.Code.Should().Be(ErrorCodes.TokenRevoked);

        if (suspend)
        {
            await context.StatusHandler().Handle(
                new ChangeUserStatusCommand(administrator.Id, teacher.Id, "Active"), CancellationToken.None);
            var stillRevoked = await FluentActions.Awaiting(() => context.RefreshAsync(session.RefreshToken))
                .Should().ThrowAsync<AppException>();
            stillRevoked.Which.Code.Should().Be(ErrorCodes.TokenRevoked);
        }

        var newSession = await context.SignInAsync(teacher.Email);
        var newBearer = await AuthenticateBearerAsync(context.Identity, newSession.AccessToken);
        newBearer.Succeeded.Should().BeTrue();
        newBearer.Principal!.IsInRole(suspend ? "Teacher" : "User").Should().BeTrue();
    }

    [Fact]
    public async Task Logout_revokes_only_the_presented_refresh_token()
    {
        await using var context = await UserManagementTestContext.CreateAsync();
        context.Identity.Time.Now = DateTimeOffset.UtcNow;
        var student = await context.AddUserAsync("student@example.org");
        var first = await context.SignInAsync(student.Email);
        var other = await context.SignInAsync(student.Email);

        await context.Identity.LogoutHandler().Handle(new LogoutCommand(first.RefreshToken), CancellationToken.None);

        var revoked = await FluentActions.Awaiting(() => context.RefreshAsync(first.RefreshToken))
            .Should().ThrowAsync<AppException>();
        revoked.Which.Code.Should().Be(ErrorCodes.TokenRevoked);
        (await context.RefreshAsync(other.RefreshToken)).RefreshToken.Should().NotBe(other.RefreshToken);
        (await AuthenticateBearerAsync(context.Identity, first.AccessToken)).Succeeded.Should().BeTrue();
    }

    private static async Task<AuthenticateResult> AuthenticateBearerAsync(IdentityTestContext context, string token)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddToeicSpaceJwtAuthentication(CreateConfiguration(context));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var request = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        request.Request.Headers.Authorization = $"Bearer {token}";
        return await request.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
    }

    private static string CreateToken(
        IdentityTestContext context,
        SigningCredentials credentials,
        string tokenType)
        => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = context.Issuer,
            Audience = context.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            TokenType = tokenType,
            SigningCredentials = credentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Admin.Id.ToString(),
                ["role"] = "Admin"
            }
        });

    private static async Task<TokenValidationResult> ValidateAsync(
        IdentityTestContext context,
        string token,
        string? audience = null)
    {
        var services = new ServiceCollection();
        services.AddToeicSpaceJwtAuthentication(CreateConfiguration(context, audience));
        await using var provider = services.BuildServiceProvider();

        var parameters = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme)
            .TokenValidationParameters;

        return await new JsonWebTokenHandler().ValidateTokenAsync(token, parameters);
    }
    private static IConfiguration CreateConfiguration(IdentityTestContext context, string? audience = null)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = context.Issuer,
                ["Jwt:Audience"] = audience ?? context.Audience,
                ["Jwt:PublicKey"] = context.PublicKey
            })
            .Build();
}
