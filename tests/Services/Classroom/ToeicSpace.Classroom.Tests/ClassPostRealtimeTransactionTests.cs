using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

// Relational (SQLite file) tests: InMemory has no transactions, so commit gating is only observable here.
public sealed class ClassPostRealtimeTransactionTests : IDisposable
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"classroom-rt-{Guid.NewGuid():N}.db");
    private readonly Guid classId = Guid.NewGuid();
    private readonly Guid student = Guid.NewGuid();

    public ClassPostRealtimeTransactionTests()
    {
        using var db = Open(null);
        // The model has one MySQL IF() computed column (InstantMeeting); SQLite spells it IIF().
        db.Database.ExecuteSqlRaw(db.Database.GenerateCreateScript().Replace("IF(`", "IIF(`"));
        db.SuppressActivityEvents = true;
        db.AddRange(new Class { Id = classId, Code = "RT", Name = "Realtime" },
            new ClassEnrollment { ClassId = classId, StudentId = student });
        db.SaveChanges();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(file);
    }

    private ClassroomDbContext Open(IClassroomRealtime? realtime)
    {
        return new(new DbContextOptionsBuilder<ClassroomDbContext>().UseSqlite($"Data Source={file}").Options,
            new Host(), realtime);
    }

    private ClassPost Post() => new() { ClassId = classId, AuthorId = student, PostType = "Discussion", Content = "x" };

    // Records each event together with whether its post was already visible to an independent connection.
    private sealed class Recorder(Func<ClassroomDbContext> reader) : IClassroomRealtime
    {
        public List<(PostChangeKind Kind, PostChange Change, bool Committed)> Seen { get; } = [];
        public bool Fail { get; init; }
        public Task PublishAsync(PostChangeKind kind, PostChange change)
        {
            using var other = reader();
            Seen.Add((kind, change, other.ClassPosts.AsNoTracking().Any(x => x.Id == change.PostId)));
            return Fail ? throw new IOException("hub offline") : Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Owned_transaction_dispatches_only_after_commit()
    {
        var recorder = new Recorder(() => Open(null));
        await using var db = Open(recorder);
        var post = Post();
        db.Add(post);
        await db.SaveChangesAsync();
        var seen = Assert.Single(recorder.Seen);
        Assert.Equal(PostChangeKind.PostCreated, seen.Kind);
        Assert.True(seen.Committed);
    }

    [Fact]
    public async Task Externally_owned_transaction_defers_until_its_commit()
    {
        var recorder = new Recorder(() => Open(null));
        await using var db = Open(recorder);
        await using var tx = await db.Database.BeginTransactionAsync();
        var first = Post();
        db.Add(first);
        await db.SaveChangesAsync();
        var second = Post();
        db.Add(second);
        await db.SaveChangesAsync();
        Assert.Empty(recorder.Seen);
        await tx.CommitAsync();
        Assert.Equal(new[] { first.Id, second.Id }, recorder.Seen.Select(x => x.Change.PostId));
        Assert.All(recorder.Seen, x => Assert.True(x.Committed));
    }

    [Fact]
    public async Task Externally_owned_rollback_dispatches_nothing_and_does_not_leak_into_next_commit()
    {
        var recorder = new Recorder(() => Open(null));
        await using var db = Open(recorder);
        var discarded = Post();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            db.Add(discarded);
            await db.SaveChangesAsync();
            await tx.RollbackAsync();
        }
        Assert.Empty(recorder.Seen);
        db.ChangeTracker.Clear();
        var kept = Post();
        db.Add(kept);
        await db.SaveChangesAsync();
        Assert.Equal(kept.Id, Assert.Single(recorder.Seen).Change.PostId);
    }

    [Fact]
    public async Task Disposed_uncommitted_transaction_dispatches_nothing()
    {
        var recorder = new Recorder(() => Open(null));
        await using (var db = Open(recorder))
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            db.Add(Post());
            await db.SaveChangesAsync();
        }
        Assert.Empty(recorder.Seen);
        await using var check = Open(null);
        Assert.False(await check.ClassPosts.AnyAsync());
    }

    [Fact]
    public async Task Failed_save_dispatches_nothing()
    {
        var recorder = new Recorder(() => Open(null));
        await using var db = Open(recorder);
        var post = Post();
        db.Add(post);
        await db.SaveChangesAsync();
        db.Add(new ClassPostReaction { PostId = post.Id, UserId = student });
        await db.SaveChangesAsync();
        recorder.Seen.Clear();
        await using var duplicate = Open(recorder);
        duplicate.Add(new ClassPostReaction { PostId = post.Id, UserId = student });
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
        Assert.Empty(recorder.Seen);
    }

    [Fact]
    public async Task Delivery_failure_keeps_committed_state()
    {
        var recorder = new Recorder(() => Open(null)) { Fail = true };
        await using var db = Open(recorder);
        var post = Post();
        db.Add(post);
        await db.SaveChangesAsync();
        Assert.Single(recorder.Seen);
        await using var check = Open(null);
        Assert.True(await check.ClassPosts.AnyAsync(x => x.Id == post.Id));
        Assert.Equal(1, await check.Set<ToeicSpace.BuildingBlocks.Persistence.LmsOutboxMessage>().CountAsync());
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Classroom.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
