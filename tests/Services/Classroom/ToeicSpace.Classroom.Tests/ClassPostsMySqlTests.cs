using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassPostsMySqlTests
{
    private static ClassroomDbContext Open(bool publish = false)
    {
        var connection = Environment.GetEnvironmentVariable("CLASSROOM_SCHEDULING_TEST_DB");
        if (connection == null || !new MySqlConnectionStringBuilder(connection).Database.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use a disposable *_test database.");
        return new(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseMySql(connection, new MySqlServerVersion(new Version(8, 4, 0))).Options) { PublishPosts = publish };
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
    public async Task Publication_and_outbox_share_transaction_and_concurrent_identity()
    {
        await using var db = Open(true);
        var seed = await Seed(db);
        var now = DateTime.UtcNow;
        var material = new ClassroomMaterial { ClassId = seed.ClassId, Title = "Lesson", Kind = "Link",
            Status = "Draft", CreatedAt = now, UpdatedAt = now, CreatedBy = Guid.NewGuid() };
        var assignment = new ClassAssignment { ClassId = seed.ClassId, Title = "Test", AvailableFrom = now,
            CreatedAt = now, UpdatedAt = now, Revision = Guid.NewGuid() };
        db.AddRange(material, assignment, new ClassEnrollment { ClassId = seed.ClassId,
            StudentId = Guid.NewGuid(), EnrolledAt = now });
        await db.SaveChangesAsync();

        await using (var rollback = Open(true))
        await using (var transaction = await rollback.Database.BeginTransactionAsync())
        {
            (await rollback.ClassroomMaterials.SingleAsync(m => m.Id == material.Id)).Status = "Published";
            (await rollback.ClassAssignments.SingleAsync(a => a.Id == assignment.Id)).Status = AssignmentStatus.Published;
            await rollback.SaveChangesAsync();
            var staged = await rollback.ClassPosts.Where(p => p.ClassId == seed.ClassId && p.ReferenceId != null)
                .Select(p => p.Id).ToArrayAsync();
            Assert.Equal(2, staged.Length);
            Assert.Equal(2, await rollback.Set<LmsOutboxMessage>().CountAsync(e => staged.Contains(e.Id)));
            await transaction.RollbackAsync();
        }
        Assert.False(await db.ClassPosts.AnyAsync(p => p.ClassId == seed.ClassId && p.ReferenceId != null));
        await using var left = Open(true);
        await using var right = Open(true);
        foreach (var writer in new[] { left, right })
        {
            var m = await writer.ClassroomMaterials.SingleAsync(x => x.Id == material.Id);
            var a = await writer.ClassAssignments.SingleAsync(x => x.Id == assignment.Id);
            Assert.Equal("Draft", m.Status);
            Assert.Equal(AssignmentStatus.Draft, a.Status);
            m.Status = "Published";
            a.Status = AssignmentStatus.Published;
            a.Touch(Guid.NewGuid(), now);
        }
        static async Task Write(ClassroomDbContext writer)
        {
            try { await new UnitOfWork(writer).SaveChangesAsync(); }
            catch (ClassRuleException e) when (e.Code is "unique_constraint" or "concurrency_conflict") { }
        }
        await Task.WhenAll(Write(left), Write(right));
        var ids = await db.ClassPosts.Where(p => p.ClassId == seed.ClassId && p.ReferenceId != null)
            .Select(p => p.Id).ToArrayAsync();
        Assert.Equal(2, ids.Length);
        Assert.Equal(2, await db.Set<LmsOutboxMessage>().CountAsync(e => ids.Contains(e.Id)));
        Assert.Equal(3, (await new PostRepository(db).ReadAsync(seed.ClassId, null, Guid.NewGuid(), 1, 20, default)).TotalCount);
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
