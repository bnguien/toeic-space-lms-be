using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Security;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

/// <summary>Test-only keys: random per run, never the development key.</summary>
internal static class TestCipher
{
    public static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
    public static readonly IMessageCipher Default = Create("test", ("test", Key));

    public static IMessageCipher Create(string active, params (string Id, byte[] Key)[] keys) =>
        Create(active, "Testing", keys);

    public static IMessageCipher Create(string active, string environment, params (string Id, byte[] Key)[] keys)
    {
        var options = new MessagingEncryptionOptions { ActiveKeyId = active };
        foreach (var (id, key) in keys) options.Keys[id] = Convert.ToBase64String(key);
        return new AesGcmMessageCipher(Options.Create(options), new TestHost(environment));
    }

    public static MessagingRepository Repository(ClassroomDbContext db, IMessageCipher? cipher = null,
        ILogger<MessagingRepository>? logger = null) =>
        new(db, cipher ?? Default, logger ?? NullLogger<MessagingRepository>.Instance);

    internal sealed class TestHost(string environment) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environment;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

public sealed class MessageEncryptionTests
{
    private static readonly Guid ConversationId = Guid.NewGuid();
    private static byte[] NewKey() => RandomNumberGenerator.GetBytes(32);

    [Fact]
    public void Round_trip_keeps_text_and_uses_versioned_format_with_fresh_nonces()
    {
        var text = "Chào cô, em nộp bài muộn ạ 😅 " + new string('x', 1900);
        var first = TestCipher.Default.Encrypt(text, ConversationId, 7);
        var second = TestCipher.Default.Encrypt(text, ConversationId, 7);

        Assert.StartsWith("v1:test:", first);
        Assert.DoesNotContain("Chào", first);
        Assert.NotEqual(first, second); // random 96-bit nonce per message
        Assert.True(TestCipher.Default.TryDecrypt(first, ConversationId, 7, out var plain, out var keyId));
        Assert.Equal((text, "test"), (plain, keyId));
    }

    [Fact]
    public void Tampered_ciphertext_is_rejected()
    {
        var stored = TestCipher.Default.Encrypt("điểm 900", ConversationId, 1);
        var payload = Convert.FromBase64String(stored.Split(':')[2]);
        foreach (var index in new[] { 0, 12, payload.Length - 1 }) // nonce, ciphertext, tag
        {
            var copy = (byte[])payload.Clone();
            copy[index] ^= 0x01;
            Assert.False(TestCipher.Default.TryDecrypt($"v1:test:{Convert.ToBase64String(copy)}", ConversationId, 1, out var plain, out _));
            Assert.Equal(string.Empty, plain);
        }
        foreach (var malformed in new[] { "", "hello", "v2:test:AAAA", "v1:test:not-base64!", "v1:test:AAAA", "v1:bad id:AAAA", "v1:test" })
            Assert.False(TestCipher.Default.TryDecrypt(malformed, ConversationId, 1, out _, out _));
    }

    [Fact]
    public void Associated_data_binds_ciphertext_to_conversation_and_sequence()
    {
        var stored = TestCipher.Default.Encrypt("only here", ConversationId, 5);
        Assert.False(TestCipher.Default.TryDecrypt(stored, ConversationId, 6, out _, out _));
        Assert.False(TestCipher.Default.TryDecrypt(stored, Guid.NewGuid(), 5, out _, out _));
        Assert.True(TestCipher.Default.TryDecrypt(stored, ConversationId, 5, out _, out _));
    }

    [Fact]
    public void Rotation_keeps_old_rows_readable_and_writes_with_the_active_key()
    {
        var k1 = NewKey();
        var k2 = NewKey();
        var before = TestCipher.Create("k1", ("k1", k1)).Encrypt("old", ConversationId, 1);
        var rotated = TestCipher.Create("k2", ("k1", k1), ("k2", k2));

        Assert.True(rotated.TryDecrypt(before, ConversationId, 1, out var old, out var oldKey));
        Assert.Equal(("old", "k1"), (old, oldKey));
        var after = rotated.Encrypt("new", ConversationId, 2);
        Assert.StartsWith("v1:k2:", after);

        // Once k1 is retired the old row is reported (with its key id) instead of throwing.
        var retired = TestCipher.Create("k2", ("k2", k2));
        Assert.False(retired.TryDecrypt(before, ConversationId, 1, out _, out var missing));
        Assert.Equal("k1", missing);
        Assert.True(retired.TryDecrypt(after, ConversationId, 2, out var fresh, out _));
        Assert.Equal("new", fresh);
    }

    [Fact]
    public void Same_key_under_another_id_does_not_decrypt_with_wrong_key()
    {
        var stored = TestCipher.Create("a", ("a", NewKey())).Encrypt("x", ConversationId, 1);
        Assert.False(TestCipher.Create("a", ("a", NewKey())).TryDecrypt(stored, ConversationId, 1, out _, out _));
    }

    [Fact]
    public void Key_ring_value_is_merged_with_keys()
    {
        var k1 = NewKey();
        var k2 = NewKey();
        var options = new MessagingEncryptionOptions
        {
            ActiveKeyId = "k2", KeyRing = $" k1={Convert.ToBase64String(k1)} , k2={Convert.ToBase64String(k2)} "
        };
        var (active, keys) = MessageEncryption.Load(options, new TestCipher.TestHost("Production"));
        Assert.Equal("k2", active);
        Assert.Equal(["k1", "k2"], keys.Keys.Order());
    }

    private static async Task<Exception?> StartAsync(string environment, Dictionary<string, string?> settings)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment, DisableDefaults = true, Configuration = new ConfigurationManager()
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddMessageEncryption(builder.Configuration);
        using var host = builder.Build();
        try
        {
            await host.StartAsync();
            await host.StopAsync();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("prod", null)]
    [InlineData("prod", "c2hvcnQ=")] // 5 bytes
    [InlineData("prod", "not base64")]
    [InlineData("other", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")] // active id without a key
    [InlineData("prod", MessageEncryption.DevelopmentKey)] // the public dev key
    public async Task Production_startup_fails_fast_without_a_valid_key(string? active, string? key)
    {
        var settings = new Dictionary<string, string?> { ["Messaging:Encryption:ActiveKeyId"] = active };
        if (key != null) settings[$"Messaging:Encryption:Keys:{(active == "other" ? "prod" : active)}"] = key;
        var error = await StartAsync("Production", settings);
        var failure = Assert.IsType<OptionsValidationException>(error);
        Assert.Contains("Messaging:Encryption", failure.Message);
        if (key != null) Assert.DoesNotContain(key, failure.Message); // never echo key material
    }

    [Fact]
    public async Task Production_starts_with_a_real_key()
    {
        Assert.Null(await StartAsync("Production", new()
        {
            ["Messaging:Encryption:ActiveKeyId"] = "2026-12",
            ["Messaging:Encryption:Keys:2026-12"] = Convert.ToBase64String(NewKey())
        }));
    }

    [Fact]
    public async Task Shipped_development_settings_start_in_development_only()
    {
        var file = FindUp(Path.Combine("src", "Services", "Classroom", "ToeicSpace.Classroom.API", "appsettings.Development.json"));
        var config = new ConfigurationBuilder().AddJsonFile(file).Build();
        var settings = config.AsEnumerable().Where(x => x.Key.StartsWith("Messaging:", StringComparison.Ordinal))
            .ToDictionary(x => x.Key, x => x.Value);
        Assert.Equal(MessageEncryption.DevelopmentKey, settings["Messaging:Encryption:Keys:dev-only"]);
        Assert.Null(await StartAsync("Development", settings));
        Assert.Null(await StartAsync("Testing", settings));
        Assert.IsType<OptionsValidationException>(await StartAsync("Staging", settings));
        Assert.IsType<OptionsValidationException>(await StartAsync("Production", settings));
    }

    private static string FindUp(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException(relative);
    }
}

/// <summary>Raw rows in a real relational database (SQLite): no plaintext at rest, and bad rows never break reads.</summary>
public sealed class MessageEncryptionStorageTests : IDisposable
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"classroom-enc-{Guid.NewGuid():N}.db");
    private readonly Conversation conversation;
    private readonly Guid teacher = Guid.NewGuid();
    private readonly Guid student = Guid.NewGuid();

    public MessageEncryptionStorageTests()
    {
        using var db = Open();
        db.Database.ExecuteSqlRaw(db.Database.GenerateCreateScript().Replace("IF(`", "IIF(`"));
        conversation = new Conversation { PairKey = Conversation.KeyFor(teacher, student), CreatedBy = teacher };
        conversation.Participants.Add(new ConversationParticipant { ConversationId = conversation.Id, UserId = teacher, Role = "Teacher" });
        conversation.Participants.Add(new ConversationParticipant { ConversationId = conversation.Id, UserId = student, Role = "Student" });
        db.Add(conversation);
        db.SaveChanges();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(file);
    }

    private ClassroomDbContext Open() =>
        new(new DbContextOptionsBuilder<ClassroomDbContext>().UseSqlite($"Data Source={file}").Options);

    private List<(Guid Id, string Content)> RawRows()
    {
        using var connection = new SqliteConnection($"Data Source={file}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Content FROM Messages ORDER BY Sequence";
        using var reader = command.ExecuteReader();
        var rows = new List<(Guid, string)>();
        while (reader.Read()) rows.Add((Guid.Parse(reader.GetString(0)), reader.GetString(1)));
        return rows;
    }

    private void Raw(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = new SqliteConnection($"Data Source={file}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task Database_rows_hold_no_plaintext_and_reads_decrypt()
    {
        const string secret = "Mật khẩu wifi lớp là toeic2026";
        await using (var db = Open())
        {
            var repository = TestCipher.Repository(db);
            var sent = await repository.AppendAsync(conversation.Id, student, secret, default);
            Assert.Equal(secret, sent.Content);
            await repository.AppendAsync(conversation.Id, teacher, "Cô nhận được rồi", default);
        }

        var rows = RawRows();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.StartsWith("v1:test:", row.Content);
            Assert.DoesNotContain("toeic2026", row.Content);
            Assert.DoesNotContain("Cô nhận", row.Content);
        });
        // The whole database file never contains the text either (no other column copies it).
        SqliteConnection.ClearAllPools();
        var bytes = await File.ReadAllBytesAsync(file);
        Assert.Equal(-1, bytes.AsSpan().IndexOf("toeic2026"u8));

        await using var read = Open();
        var reader = TestCipher.Repository(read);
        var page = await reader.MessagesAsync(conversation.Id, teacher, null, 30, default);
        Assert.Equal([secret, "Cô nhận được rồi"], page.Items.Select(x => x.Content));
        var list = await reader.ListAsync(teacher, new HashSet<Guid> { student }, null, default);
        Assert.Equal("Cô nhận được rồi", Assert.Single(list).LastMessage!.Content); // preview is decrypted too
    }

    [Fact]
    public async Task Swapped_tampered_or_unknown_key_rows_show_a_placeholder_and_log_ids_only()
    {
        await using (var db = Open())
        {
            var repository = TestCipher.Repository(db);
            await repository.AppendAsync(conversation.Id, student, "một", default);
            await repository.AppendAsync(conversation.Id, teacher, "hai", default);
            await repository.AppendAsync(conversation.Id, student, "ba", default);
        }
        var rows = RawRows();
        // Row 1 gets row 2's ciphertext (AAD mismatch), row 3 a flipped byte, row 2 a key id nobody has.
        Raw("UPDATE Messages SET Content = $c WHERE Id = $id", ("$c", rows[1].Content), ("$id", rows[0].Id.ToString().ToUpperInvariant()));
        var payload = Convert.FromBase64String(rows[2].Content.Split(':')[2]);
        payload[^1] ^= 0xFF;
        Raw("UPDATE Messages SET Content = $c WHERE Id = $id", ("$c", $"v1:test:{Convert.ToBase64String(payload)}"),
            ("$id", rows[2].Id.ToString().ToUpperInvariant()));
        Raw("UPDATE Messages SET Content = $c WHERE Id = $id", ("$c", rows[1].Content.Replace("v1:test:", "v1:gone:")),
            ("$id", rows[1].Id.ToString().ToUpperInvariant()));

        var logger = new CapturingLogger();
        await using var read = Open();
        var repositoryRead = TestCipher.Repository(read, logger: logger);
        var page = await repositoryRead.MessagesAsync(conversation.Id, teacher, null, 30, default);
        Assert.All(page.Items, x => Assert.Equal(MessagingRepository.UndecryptablePlaceholder, x.Content));
        var list = await repositoryRead.ListAsync(teacher, new HashSet<Guid> { student }, null, default);
        Assert.Equal(MessagingRepository.UndecryptablePlaceholder, Assert.Single(list).LastMessage!.Content);

        Assert.Contains(logger.Lines, x => x.Contains(rows[1].Id.ToString()) && x.Contains("gone"));
        Assert.Contains(logger.Lines, x => x.Contains(rows[0].Id.ToString()) && x.Contains("test"));
        Assert.All(logger.Lines, line =>
        {
            Assert.DoesNotContain("một", line);
            Assert.DoesNotContain("hai", line);
            Assert.DoesNotContain(rows[1].Content.Split(':')[2], line); // no ciphertext either
        });
    }

    private sealed class CapturingLogger : ILogger<MessagingRepository>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception) + exception);
    }
}
