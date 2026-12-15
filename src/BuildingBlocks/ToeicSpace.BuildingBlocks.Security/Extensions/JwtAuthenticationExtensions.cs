using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using ToeicSpace.BuildingBlocks.Security.Agents;
using ToeicSpace.BuildingBlocks.Security.Jwt;

namespace ToeicSpace.BuildingBlocks.Security.Extensions;

public static class JwtAuthenticationExtensions
{
    /// <summary>
    /// Validates ES256 access tokens issued by the Identity service.
    /// Reads Jwt:Issuer, Jwt:Audience and Jwt:PublicKey unless a validation key is passed in.
    /// </summary>
    public static AuthenticationBuilder AddToeicSpaceJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        ECDsa? validationKey = null)
    {
        var section = configuration.GetSection(AccessTokenDefaults.SectionName);
        var issuer = section["Issuer"];
        var audience = section["Audience"];

        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                "JWT settings are missing. Configure 'Jwt:Issuer' and 'Jwt:Audience'.");
        }

        var publicKey = validationKey is null
            ? EcdsaKeyLoader.LoadPublicKey(section["PublicKey"], "Jwt:PublicKey")
            : EcdsaKeyLoader.ToPublicKey(validationKey);

        var signingKey = new ECDsaSecurityKey(publicKey)
        {
            KeyId = EcdsaKeyLoader.ComputeKeyId(publicKey)
        };

        // Shared by every service: the writes a delegated assistant token may perform (AgentAccess:ActAllowlist).
        var allowlist = AgentActAllowlist.FromConfiguration(configuration);
        services.AddSingleton(allowlist);

        // Idempotency-Key on agent.act writes (UseAgentIdempotency). A Redis IDistributedCache registered by the
        // service wins; otherwise the in-process memory cache is used.
        services.AddDistributedMemoryCache();
        services.TryAddSingleton(AgentIdempotencyOptions.FromConfiguration(configuration));

        return services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;

                // Do not tell callers why a token was rejected.
                options.IncludeErrorDetails = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [AccessTokenDefaults.Algorithm],
                    ValidTypes = [AccessTokenDefaults.TokenType],
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    ClockSkew = AccessTokenDefaults.ClockSkew,
                    NameClaimType = AccessTokenDefaults.SubjectClaim,
                    RoleClaimType = AccessTokenDefaults.RoleClaim
                };

                options.Events = new JwtBearerEvents
                {
                    // Assistant tokens: agent.read may only read; agent.act (a teacher's delegated token) may read
                    // and perform the allowlisted writes, still as that teacher. See AgentAccessGuard.
                    OnTokenValidated = context =>
                    {
                        var decision = AgentAccessGuard.Evaluate(context.Principal, context.HttpContext, allowlist);
                        AgentAccessGuard.Log(context.HttpContext, context.Principal, decision);

                        if (decision == AgentAccessDecision.ReadOnlyViolation)
                        {
                            context.Fail("Assistant tokens are read-only.");
                        }
                        else if (decision == AgentAccessDecision.ActionNotAllowed)
                        {
                            context.HttpContext.Items[AgentAccessGuard.DeniedItem] = true;
                            context.Fail(AgentAccessGuard.NotAllowedCode);
                        }

                        return Task.CompletedTask;
                    },

                    // A refused agent.act request is answered 403 agent_action_not_allowed instead of a bare 401.
                    OnChallenge = async context =>
                    {
                        if (context.HttpContext.Items.ContainsKey(AgentAccessGuard.DeniedItem))
                        {
                            context.HandleResponse();
                            await AgentAccessGuard.WriteNotAllowedAsync(context.HttpContext);
                        }
                    }
                };
            });
    }
}
