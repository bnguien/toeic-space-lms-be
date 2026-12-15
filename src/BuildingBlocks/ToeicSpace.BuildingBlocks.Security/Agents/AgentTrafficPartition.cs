using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ToeicSpace.BuildingBlocks.Security.Jwt;

namespace ToeicSpace.BuildingBlocks.Security.Agents;

/// <summary>
/// Gateway rate-limit partition for the assistant. Every delegated call (scope agent.act) arrives from the one
/// SeasonedAgents host, so a per-IP limit would make all teachers share one budget. A request whose bearer token is a
/// <b>verified</b> agent.act token (signature, issuer, audience, lifetime) is limited per teacher (<c>sub</c>) instead;
/// anything else, including unverifiable or forged tokens, stays on the per-IP limit. Only Identity can mint such a
/// token, and only for the configured agent key, so this cannot be used to escape the IP limit.
/// </summary>
public sealed class AgentTrafficPartition
{
    public const string SectionName = "GatewayRateLimit";

    /// <summary>HttpContext item holding the verified teacher id of an agent.act request.</summary>
    public const string SubjectItem = "toeicspace.agent.sub";

    private const int MaxTokenLength = 8192;

    private readonly JsonWebTokenHandler _handler = new();
    private readonly TokenValidationParameters _parameters;

    public AgentTrafficPartition(string issuer, string audience, ECDsa publicKey, int permitPerTeacher, int permitPerAddress)
    {
        var signingKey = new ECDsaSecurityKey(publicKey) { KeyId = EcdsaKeyLoader.ComputeKeyId(publicKey) };
        _parameters = new TokenValidationParameters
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
            ClockSkew = AccessTokenDefaults.ClockSkew
        };
        PermitPerTeacher = permitPerTeacher;
        PermitPerAddress = permitPerAddress;
    }

    /// <summary>Requests per minute one teacher's assistant calls may make through the gateway.</summary>
    public int PermitPerTeacher { get; }

    /// <summary>Backstop: requests per minute of all verified assistant calls from one address.</summary>
    public int PermitPerAddress { get; }

    /// <summary>
    /// The partition, or null (per-IP only) when it is switched off or the gateway has no JWT settings.
    /// Reads Jwt:Issuer, Jwt:Audience, Jwt:PublicKey and GatewayRateLimit:{AgentPartition,AgentPermitPerTeacher,AgentPermitPerAddress}.
    /// </summary>
    public static AgentTrafficPartition? FromConfiguration(IConfiguration configuration)
    {
        var limits = configuration.GetSection(SectionName);
        if (!limits.GetValue("AgentPartition", true))
        {
            return null;
        }

        var jwt = configuration.GetSection(AccessTokenDefaults.SectionName);
        var issuer = jwt["Issuer"];
        var audience = jwt["Audience"];
        var publicKey = jwt["PublicKey"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(publicKey))
        {
            return null;
        }

        var perTeacher = limits.GetValue("AgentPermitPerTeacher", 120);
        var perAddress = limits.GetValue("AgentPermitPerAddress", 3000);
        if (perTeacher <= 0 || perAddress < perTeacher)
        {
            throw new InvalidOperationException(
                "GatewayRateLimit: AgentPermitPerTeacher must be positive and not above AgentPermitPerAddress.");
        }

        return new AgentTrafficPartition(
            issuer, audience, EcdsaKeyLoader.LoadPublicKey(publicKey, "Jwt:PublicKey"), perTeacher, perAddress);
    }

    /// <summary>The teacher id of a verified agent.act bearer token, otherwise null.</summary>
    public async Task<string?> DelegatedSubjectAsync(string? authorization)
    {
        const string bearer = "Bearer ";
        if (authorization is null || !authorization.StartsWith(bearer, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization[bearer.Length..].Trim();
        if (token.Length is 0 or > MaxTokenLength || !_handler.CanReadToken(token))
        {
            return null;
        }

        // Cheap filter first: only tokens that claim agent.act pay for a signature check.
        try
        {
            var unverified = _handler.ReadJsonWebToken(token);
            if (!unverified.TryGetPayloadValue<string>(AccessTokenDefaults.ScopeClaim, out var claimed)
                || claimed != AccessTokenDefaults.AgentActScope)
            {
                return null;
            }
        }
        catch (ArgumentException)
        {
            return null;
        }

        var result = await _handler.ValidateTokenAsync(token, _parameters);
        if (!result.IsValid
            || !result.Claims.TryGetValue(AccessTokenDefaults.ScopeClaim, out var scope)
            || scope as string != AccessTokenDefaults.AgentActScope
            || !result.Claims.TryGetValue(AccessTokenDefaults.SubjectClaim, out var sub)
            || sub is not string subject
            || !Guid.TryParse(subject, out _))
        {
            return null;
        }

        return subject;
    }
}
