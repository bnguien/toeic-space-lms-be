using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassPostsMySqlTests
{
    private static ClassroomDbContext Open()
    {
        var connection = Environment.GetEnvironmentVariable("CLASSROOM_SCHEDULING_TEST_DB");
        if (connection == null || !new MySqlConnectionStringBuilder(connection).Database.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use a disposable *_test database.");
        return new(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseMySql(connection, new MySqlServerVersion(new Version(8, 4, 0))).Options);
    }

    private static async Task<ClassPost> Seed(ClassroomDbContext db)
    {
        await db.Database.MigrateAsync();
        var classroom = new Class { Code = Guid.NewGuid().ToString("N"), Name = "Posts", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        var post = new ClassPost { ClassId = classroom.Id, AuthorId = Guid.NewGuid(), PostType = "Discussion", Content = "Text" };
        db.AddRange(classroom, post);
        await db.SaveChangesAsync();
        return post;
    }

    [SchedulingMySqlFact]
    public async Task Concurrent_heart_retries_converge_to_one_then_zero()
    {
        await using var db = Open();
        var p = await Seed(db);
        var actor = Guid.NewGuid();
        async Task Write(bool add)
        {
            await using var writer = Open();
            var result = await new PostRepository(writer).SetHeartAsync(p.ClassId, p.Id, actor, add, default);
            Assert.Equal(add, result.IsHeartedByMe);
            Assert.Equal(add ? 1 : 0, result.HeartCount);
        }
        await Task.WhenAll(Write(true), Write(true));
        var item = Assert.Single((await new PostRepository(db).ReadAsync(p.ClassId, null, actor, 1, 20, default)).Items);
        Assert.Equal((1, true), (item.HeartCount, item.IsHeartedByMe));
        await Task.WhenAll(Write(false), Write(false));
        Assert.False(await db.ClassPostReactions.AnyAsync(x => x.PostId == p.Id));
    }

    [SchedulingMySqlFact]
    public async Task Two_writers_claiming_one_file_commit_only_one_new_post()
    {
        await using var db = Open();
        var p = await Seed(db);
        var file = new ClassPostAttachment { ClassId = p.ClassId, UploadedBy = p.AuthorId!.Value,
            ObjectKey = Guid.NewGuid().ToString(), Status = "Ready", FileName = "x.pdf", ContentType = "application/pdf", SizeBytes = 1 };
        db.Add(file);
        await db.SaveChangesAsync();
        await using var first = Open();
        await using var second = Open();
        foreach (var writer in new[] { first, second })
        {
            var claim = Assert.Single(await new PostRepository(writer).PendingAsync(p.ClassId, file.UploadedBy, [file.Id], default));
            var post = new ClassPost { ClassId = p.ClassId, PostType = "Discussion", AuthorId = file.UploadedBy };
            writer.Add(post);
            claim.PostId = post.Id;
            claim.Status = "Attached";
        }
        static async Task<bool> Commit(ClassroomDbContext writer)
        {
            try { await new UnitOfWork(writer).SaveChangesAsync(); return true; }
            catch (ClassRuleException ex) when (ex.Code == "concurrency_conflict") { return false; }
        }
        Assert.Single(await Task.WhenAll(Commit(first), Commit(second)), ok => ok);
        var winner = await db.ClassPosts.SingleAsync(x => x.ClassId == p.ClassId && x.Id != p.Id);
        await db.Entry(file).ReloadAsync();
        Assert.Equal(winner.Id, file.PostId);
    }
}
