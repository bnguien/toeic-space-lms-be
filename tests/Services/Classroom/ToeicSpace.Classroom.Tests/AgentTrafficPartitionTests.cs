using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ToeicSpace.BuildingBlocks.Security.Agents;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

/// <summary>The gateway limits assistant calls per teacher only for verified agent.act tokens.</summary>
public sealed class AgentTrafficPartitionTests
{
    private const string Issuer = "toeicspace-identity";
    private const string Audience = "toeicspace-api";

    private static readonly ECDsa IdentityKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly AgentTrafficPartition Partition =
        new(Issuer, Audience, EcdsaKeyLoader.ToPublicKey(IdentityKey), permitPerTeacher: 120, permitPerAddress: 3000);

    private static string Token(
        string scope,
        string subject,
        ECDsa? key = null,
        string issuer = Issuer,
        DateTime? expires = null)
    {
        var signing = new ECDsaSecurityKey(key ?? IdentityKey);
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = Audience,
            IssuedAt = now.AddMinutes(-10),
            NotBefore = now.AddMinutes(-10),
            Expires = expires ?? now.AddMinutes(5),
            TokenType = AccessTokenDefaults.TokenType,
            SigningCredentials = new SigningCredentials(signing, AccessTokenDefaults.Algorithm),
            Claims = new Dictionary<string, object>
            {
                [AccessTokenDefaults.SubjectClaim] = subject,
                [AccessTokenDefaults.RoleClaim] = "Teacher",
                [AccessTokenDefaults.ScopeClaim] = scope
            }
        });
    }

    [Fact]
    public async Task Verified_delegated_tokens_are_keyed_by_their_teacher()
    {
        var teacherA = Guid.NewGuid().ToString();
        var teacherB = Guid.NewGuid().ToString();

        Assert.Equal(teacherA, await Partition.DelegatedSubjectAsync($"Bearer {Token("agent.act", teacherA)}"));
        Assert.Equal(teacherB, await Partition.DelegatedSubjectAsync($"bearer {Token("agent.act", teacherB)}"));
    }

    [Fact]
    public async Task Anything_else_stays_on_the_per_ip_limit()
    {
        var teacher = Guid.NewGuid().ToString();
        using var forger = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.Null(await Partition.DelegatedSubjectAsync(null));
        Assert.Null(await Partition.DelegatedSubjectAsync(""));
        Assert.Null(await Partition.DelegatedSubjectAsync("Basic abc"));
        Assert.Null(await Partition.DelegatedSubjectAsync("Bearer not-a-jwt"));
        // A normal browser session token or the read-only assistant token.
        Assert.Null(await Partition.DelegatedSubjectAsync($"Bearer {Token("", teacher)}"));
        Assert.Null(await Partition.DelegatedSubjectAsync($"Bearer {Token("agent.read", teacher)}"));
        // Forged (other key), foreign issuer, expired, or a subject that is not a user id.
        Assert.Null(await Partition.DelegatedSubjectAsync($"Bearer {Token("agent.act", teacher, key: forger)}"));
        Assert.Null(await Partition.DelegatedSubjectAsync($"Bearer {Token("agent.act", teacher, issuer: "someone-else")}"));
        Assert.Null(await Partition.DelegatedSubjectAsync(
            $"Bearer {Token("agent.act", teacher, expires: DateTime.UtcNow.AddMinutes(-5))}"));
        Assert.Null(await Partition.DelegatedSubjectAsync($"Bearer {Token("agent.act", "admin")}"));
    }

    [Fact]
    public void Configuration_switches_it_off_without_jwt_settings_and_rejects_inverted_limits()
    {
        static IConfiguration Config(params (string Key, string? Value)[] values) =>
            new ConfigurationBuilder()
                .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
                .Build();

        var pem = IdentityKey.ExportSubjectPublicKeyInfoPem();
        (string, string?)[] jwt = [("Jwt:Issuer", Issuer), ("Jwt:Audience", Audience), ("Jwt:PublicKey", pem)];

        Assert.Null(AgentTrafficPartition.FromConfiguration(Config()));
        Assert.Null(AgentTrafficPartition.FromConfiguration(Config([.. jwt, ("GatewayRateLimit:AgentPartition", "false")])));

        var partition = AgentTrafficPartition.FromConfiguration(Config(jwt));
        Assert.NotNull(partition);
        Assert.Equal(120, partition.PermitPerTeacher);
        Assert.Equal(3000, partition.PermitPerAddress);

        Assert.Throws<InvalidOperationException>(() => AgentTrafficPartition.FromConfiguration(
            Config([.. jwt, ("GatewayRateLimit:AgentPermitPerTeacher", "500"), ("GatewayRateLimit:AgentPermitPerAddress", "100")])));
    }
}
