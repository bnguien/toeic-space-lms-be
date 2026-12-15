using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ToeicSpace.Classroom.Infrastructure.Security;

/// <summary>
/// Message content at rest is AES-256-GCM ciphertext: <c>v1:&lt;keyId&gt;:&lt;base64(nonce|ciphertext|tag)&gt;</c>.
/// The associated data binds each ciphertext to its row (<c>conversationId:sequence</c>), so a value copied
/// into another row or conversation fails authentication instead of showing the wrong text.
/// </summary>
public interface IMessageCipher
{
    /// <summary>Encrypts with the active key and a fresh random 96-bit nonce.</summary>
    string Encrypt(string plaintext, Guid conversationId, long sequence);

    /// <summary>
    /// False when the value is malformed, tampered, bound to another row, or names an unknown key.
    /// <paramref name="keyId"/> is the key id read from the value (or "invalid"); it is safe to log.
    /// </summary>
    bool TryDecrypt(string stored, Guid conversationId, long sequence, out string plaintext, out string keyId);
}

public sealed class MessagingEncryptionOptions
{
    public const string Section = "Messaging:Encryption";
    /// <summary>Key id used for new messages.</summary>
    public string? ActiveKeyId { get; set; }
    /// <summary>Key id to Base64 key (32 bytes). Keep retired keys here so older rows still decrypt.</summary>
    public Dictionary<string, string> Keys { get; set; } = new(StringComparer.Ordinal);
    /// <summary>
    /// Same as <see cref="Keys"/> in one value, for environment files: <c>id=base64,id2=base64</c>.
    /// Docker Compose cannot name variables after key ids, so it passes the key ring this way.
    /// </summary>
    public string? KeyRing { get; set; }
}

public static partial class MessageEncryption
{
    public const string Version = "v1";
    public const int KeyBytes = 32;
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    /// <summary>
    /// DEV ONLY. Shipped in appsettings.Development.json and therefore public; refused outside
    /// Development/Testing so it can never protect real data.
    /// </summary>
    public const string DevelopmentKey = "vliugAgU18CEtsjJ/Y/ZVKDsVxOqt3ou3dHxXCEgNxw=";

    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}$")]
    internal static partial Regex KeyIdPattern();

    public static bool IsDevelopmentLike(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing");

    /// <summary>Reads and checks the key ring; throws with a message naming the setting, never a key.</summary>
    public static (string ActiveKeyId, IReadOnlyDictionary<string, byte[]> Keys) Load(MessagingEncryptionOptions options,
        IHostEnvironment environment)
    {
        var entries = new List<KeyValuePair<string, string>>(options.Keys);
        foreach (var part in (options.KeyRing ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var split = part.IndexOf('=');
            if (split <= 0) throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}:KeyRing must be id=base64[,id=base64].");
            entries.Add(new(part[..split].Trim(), part[(split + 1)..].Trim()));
        }
        var keys = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (id, value) in entries)
        {
            if (string.IsNullOrWhiteSpace(value)) continue; // an unset environment slot
            if (!KeyIdPattern().IsMatch(id))
                throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}: key ids use 1-32 letters, digits, '-' or '_'.");
            byte[] key;
            try { key = Convert.FromBase64String(value); }
            catch (FormatException) { throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}:Keys:{id} must be Base64."); }
            if (key.Length != KeyBytes)
                throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}:Keys:{id} must contain {KeyBytes} bytes.");
            if (!IsDevelopmentLike(environment) && value == DevelopmentKey)
                throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}:Keys:{id} is the public development key; generate a real key.");
            if (keys.TryGetValue(id, out var existing) && !existing.AsSpan().SequenceEqual(key))
                throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}: key '{id}' is configured twice with different values.");
            keys[id] = key;
        }
        var active = options.ActiveKeyId?.Trim();
        if (string.IsNullOrEmpty(active))
            throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}:ActiveKeyId is required.");
        if (!keys.ContainsKey(active))
            throw new InvalidOperationException($"{MessagingEncryptionOptions.Section}: active key '{active}' is not configured.");
        return (active, keys);
    }

    public static byte[] AssociatedData(Guid conversationId, long sequence) =>
        Encoding.UTF8.GetBytes($"{conversationId:D}:{sequence}");

    /// <summary>Registers <see cref="IMessageCipher"/> and checks the keys when the host starts.</summary>
    public static IServiceCollection AddMessageEncryption(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<MessagingEncryptionOptions>().Bind(config.GetSection(MessagingEncryptionOptions.Section)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<MessagingEncryptionOptions>, MessagingEncryptionValidator>();
        services.AddSingleton<IMessageCipher, AesGcmMessageCipher>();
        return services;
    }
}

internal sealed class MessagingEncryptionValidator(IHostEnvironment environment) : IValidateOptions<MessagingEncryptionOptions>
{
    public ValidateOptionsResult Validate(string? name, MessagingEncryptionOptions options)
    {
        try
        {
            MessageEncryption.Load(options, environment);
            return ValidateOptionsResult.Success;
        }
        catch (InvalidOperationException ex)
        {
            return ValidateOptionsResult.Fail(ex.Message);
        }
    }
}

public sealed class AesGcmMessageCipher : IMessageCipher
{
    private readonly string activeKeyId;
    private readonly IReadOnlyDictionary<string, byte[]> keys;

    public AesGcmMessageCipher(IOptions<MessagingEncryptionOptions> options, IHostEnvironment environment)
    {
        (activeKeyId, keys) = MessageEncryption.Load(options.Value, environment);
    }

    public string Encrypt(string plaintext, Guid conversationId, long sequence)
    {
        var data = Encoding.UTF8.GetBytes(plaintext);
        var payload = new byte[MessageEncryption.NonceBytes + data.Length + MessageEncryption.TagBytes];
        var nonce = payload.AsSpan(0, MessageEncryption.NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(keys[activeKeyId], MessageEncryption.TagBytes);
        aes.Encrypt(nonce, data, payload.AsSpan(MessageEncryption.NonceBytes, data.Length),
            payload.AsSpan(MessageEncryption.NonceBytes + data.Length), MessageEncryption.AssociatedData(conversationId, sequence));
        CryptographicOperations.ZeroMemory(data);
        return $"{MessageEncryption.Version}:{activeKeyId}:{Convert.ToBase64String(payload)}";
    }

    public bool TryDecrypt(string stored, Guid conversationId, long sequence, out string plaintext, out string keyId)
    {
        plaintext = string.Empty;
        keyId = "invalid";
        var parts = stored.Split(':');
        if (parts.Length != 3 || parts[0] != MessageEncryption.Version || !MessageEncryption.KeyIdPattern().IsMatch(parts[1]))
            return false;
        keyId = parts[1];
        if (!keys.TryGetValue(keyId, out var key)) return false;
        byte[] payload;
        try { payload = Convert.FromBase64String(parts[2]); }
        catch (FormatException) { return false; }
        var length = payload.Length - MessageEncryption.NonceBytes - MessageEncryption.TagBytes;
        if (length < 0) return false;
        var data = new byte[length];
        try
        {
            using var aes = new AesGcm(key, MessageEncryption.TagBytes);
            aes.Decrypt(payload.AsSpan(0, MessageEncryption.NonceBytes), payload.AsSpan(MessageEncryption.NonceBytes, length),
                payload.AsSpan(MessageEncryption.NonceBytes + length), data, MessageEncryption.AssociatedData(conversationId, sequence));
        }
        catch (AuthenticationTagMismatchException)
        {
            return false;
        }
        plaintext = Encoding.UTF8.GetString(data);
        return true;
    }
}
