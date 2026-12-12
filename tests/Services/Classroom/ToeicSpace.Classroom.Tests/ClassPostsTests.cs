using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.GetClassPosts;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostDetail;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePost;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePost;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePost;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.SetPostPin;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReplyPermission;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostReplies;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePostReply;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReply;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePostReply;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.AddPostHeart;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostHeart;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UploadPostAttachment;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.DownloadPostAttachment;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostAttachment;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.DiscardPostAttachment;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Services;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassPostsTests : IDisposable
{
    private readonly ClassroomDbContext db = new(new DbContextOptionsBuilder<ClassroomDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly ClassroomActor teacher = new(Guid.NewGuid(), false, true, false);
    private readonly ClassroomActor student = new(Guid.NewGuid(), false, false, true);
    private readonly ClassroomActor admin = new(Guid.NewGuid(), true, false, false);
    private readonly Guid id = Guid.NewGuid();
    private readonly Guid other = Guid.NewGuid();
    private readonly FakeStorage storage = new();
    private readonly ServiceProvider services;
    private readonly ISender sender;

    public ClassPostsTests()
    {
        db.Classes.AddRange(new Class { Id = id, Code = "A" }, new Class { Id = other, Code = "B" });
        db.ClassInstructors.Add(new ClassInstructor { ClassId = id, TeacherId = teacher.UserId });
        db.ClassEnrollments.Add(new ClassEnrollment
        {
            ClassId = id, StudentId = student.UserId, Status = EnrollmentStatus.Active
        });
        db.Teachers.Add(new TeacherReadModel { TeacherId = teacher.UserId, Name = "Teacher", AvatarUrl = "avatar" });
        db.Students.Add(new StudentReadModel { StudentId = student.UserId, Name = "Student" });
        db.SaveChanges();
        services = new ServiceCollection().AddLogging().AddApplicationServices()
            .AddSingleton<IUnitOfWork>(new UnitOfWork(db))
            .AddSingleton<IClassRepository>(new ClassRepository(db))
            .AddSingleton<IEnrollmentRepository>(new EnrollmentRepository(db))
            .AddSingleton<IPostRepository>(new PostRepository(db))
            .AddSingleton<IObjectStorageService>(storage).BuildServiceProvider();
        sender = services.GetRequiredService<ISender>();
    }

    public void Dispose() { services.Dispose(); db.Dispose(); }

    private Task<Guid> Create(ClassroomActor actor, string type = "Discussion", string? text = "Text", params Guid[] files) =>
        sender.Send(new CreatePostCommand(id, actor, type, null, text, files));

    private async Task Reject<T>(IRequest<T> request, int status)
    {
        var error = await Assert.ThrowsAsync<ClassRuleException>(() => sender.Send(request));
        Assert.Equal(status, error.StatusCode);
    }

    [Theory]
    [InlineData("Announcement")]
    [InlineData("Discussion")]
    public async Task Teacher_can_publish_and_edit(string type)
    {
        var p = await Create(teacher, type);
        await sender.Send(new UpdatePostCommand(id, teacher, p, "Title", "Updated"));
        var item = await sender.Send(new GetPostDetailQuery(id, student, p));
        Assert.Equal(("Teacher", "avatar", "Updated", type), (item.AuthorName, item.AvatarUrl, item.Content, item.PostType));
        Assert.Equal(teacher.UserId, item.AuthorId);
    }

    [Theory]
    [InlineData("Assignment", "x")]
    [InlineData("Material", "x")]
    [InlineData("Session", "x")]
    [InlineData("Discussion", " ")]
    [InlineData("Discussion", "<script>")]
    public async Task Invalid_manual_posts_are_rejected(string type, string content) =>
        await Reject(new CreatePostCommand(id, admin, type, null, content, null), 400);

    [Fact]
    public async Task Moderation_is_scoped_and_cannot_rewrite_authors()
    {
        var p = await Create(student);
        await Reject(new CreatePostCommand(id, student, "Announcement", null, "x", null), 403);
        await Reject(new UpdatePostCommand(id, teacher, p, null, "rewrite"), 403);
        await Reject(new UpdatePostCommand(id, admin, p, null, "rewrite"), 403);
        await Reject(new SetPostPinCommand(id, student, p, true), 403);
        await Reject(new SetPostPinCommand(id, student, p, false), 403);
        await Reject(new UpdatePostReplyPermissionCommand(id, student, p, false), 403);
        await Reject(new DeletePostCommand(other, teacher, p), 403);
        await Reject(new DeletePostCommand(other, admin, p), 404);
        await sender.Send(new UpdatePostCommand(id, student, p, null, "Updated"));
        await sender.Send(new DeletePostCommand(id, teacher, p));
        Assert.Empty((await sender.Send(new GetClassPostsQuery(id, admin, 1, 20))).Items);
        await Reject(new GetPostDetailQuery(id, student, p), 404);
        await Reject(new CreatePostReplyCommand(id, student, p, "x"), 404);
        await Reject(new AddPostHeartCommand(id, student, p), 404);
        await Reject(new RemovePostHeartCommand(id, student, p), 404);
    }

    [Fact]
    public async Task Feed_pins_and_breaks_ties_across_pages()
    {
        var ids = new[] { await Create(teacher), await Create(student), await Create(admin) }.Order().ToArray();
        var at = DateTime.UtcNow;
        foreach (var p in db.ClassPosts) p.CreatedAt = at;
        await db.SaveChangesAsync();
        await sender.Send(new SetPostPinCommand(id, teacher, ids[0], true));
        async Task<Guid> Page(int n) => Assert.Single((await sender.Send(new GetClassPostsQuery(id, student, n, 1))).Items).Id;
        Assert.Equal(ids[0], await Page(1));
        Assert.Equal(ids[2], await Page(2));
        await sender.Send(new SetPostPinCommand(id, admin, ids[0], false));
        Assert.Equal(ids[2], await Page(1));
        await Reject(new GetClassPostsQuery(id, student, 1, 101), 400);
    }

    [Fact]
    public async Task Replies_remain_visible_when_locked_and_moderation_still_works()
    {
        var p = await Create(teacher);
        var r = await sender.Send(new CreatePostReplyCommand(id, student, p, "answer"));
        await Reject(new UpdatePostReplyCommand(id, teacher, p, r, "rewrite"), 403);
        await Reject(new DeletePostReplyCommand(other, admin, p, r), 404);
        await Reject(new GetPostRepliesQuery(other, admin, p, 1, 20), 404);
        await Reject(new CreatePostReplyCommand(id, student, p, " "), 400);
        await sender.Send(new UpdatePostReplyCommand(id, student, p, r, "Edited"));
        await sender.Send(new UpdatePostReplyPermissionCommand(id, teacher, p, false));
        await Reject(new CreatePostReplyCommand(id, student, p, "second"), 409);
        var reply = Assert.Single((await sender.Send(new GetPostRepliesQuery(id, student, p, 1, 20))).Items);
        Assert.Equal(("Edited", "Student"), (reply.Content, reply.AuthorName));
        Assert.Equal(1, (await sender.Send(new GetPostDetailQuery(id, student, p))).ReplyCount);
        await sender.Send(new DeletePostReplyCommand(id, teacher, p, r));
        Assert.Equal(0, (await sender.Send(new GetPostDetailQuery(id, student, p))).ReplyCount);
    }

    [Fact]
    public async Task Heart_retries_are_private_idempotent_and_silent()
    {
        var p = await Create(student);
        var add = new AddPostHeartCommand(id, student, p);
        var remove = new RemovePostHeartCommand(id, student, p);
        Assert.Equal(0, (await sender.Send(remove)).HeartCount);
        Assert.True((await sender.Send(add)).IsHeartedByMe);
        Assert.Equal(1, (await sender.Send(add)).HeartCount);
        Assert.Equal(2, (await sender.Send(new AddPostHeartCommand(id, teacher, p))).HeartCount);
        var feed = Assert.Single((await sender.Send(new GetClassPostsQuery(id, student, 1, 20))).Items);
        Assert.Equal((2, true), (feed.HeartCount, feed.IsHeartedByMe));
        Assert.False((await sender.Send(new GetPostDetailQuery(id, admin, p))).IsHeartedByMe);
        Assert.False((await sender.Send(remove)).IsHeartedByMe);
        Assert.Equal(1, (await sender.Send(remove)).HeartCount);
        Assert.Equal(teacher.UserId, db.ClassPostReactions.Single().UserId);
        Assert.Empty(db.Set<LmsOutboxMessage>());
    }

    [Fact]
    public async Task Deleted_class_blocks_posts_even_with_membership_and_assignment()
    {
        var post = await Create(student);
        db.Classes.Single(x => x.Id == id).Status = ClassStatus.Deleted;
        await db.SaveChangesAsync();
        foreach (var actor in new[] { admin, teacher, student })
        {
            await Reject(new GetClassPostsQuery(id, actor, 1, 20), 404);
            await Reject(new GetPostDetailQuery(id, actor, post), 404);
            await Reject(new AddPostHeartCommand(id, actor, post), 404);
        }
    }

    [Fact]
    public async Task Membership_is_rechecked_for_each_operation()
    {
        var p = await Create(teacher);
        await Reject(new GetClassPostsQuery(other, student, 1, 20), 404);
        await Reject(new AddPostHeartCommand(other, admin, p), 404);
        await Reject(new AddPostHeartCommand(id, teacher with { UserId = Guid.NewGuid() }, p), 403);
        db.ClassEnrollments.Single().Status = EnrollmentStatus.Withdrawn;
        await db.SaveChangesAsync();
        await Reject(new GetPostDetailQuery(id, student, p), 404);
        await Reject(new AddPostHeartCommand(id, student, p), 404);
        await Reject(new RemovePostHeartCommand(id, student, p), 404);
    }

    [Fact]
    public async Task Files_require_confirmation_owner_class_and_live_post()
    {
        await Reject(new UploadPostAttachmentCommand(id, student, "x.exe", "application/pdf", 1, Stream.Null), 400);
        await Reject(new UploadPostAttachmentCommand(id, student, "x.pdf", "application/pdf", 52428801, Stream.Null), 400);
        var f = await sender.Send(new UploadPostAttachmentCommand(id, student, "x.pdf", "application/pdf", 1, new MemoryStream([1])));
        Assert.NotNull(storage.LastUploadedKey);
        await Reject(new CreatePostCommand(id, teacher, "Discussion", null, null, [f.Id]), 400);
        await Reject(new CreatePostCommand(other, student with { IsAdmin = true }, "Discussion", null, null, [f.Id]), 400);
        var file = db.ClassPostAttachments.Single();
        file.Status = "Uploading";
        await db.SaveChangesAsync();
        await Reject(new CreatePostCommand(id, student, "Discussion", null, null, [f.Id]), 400);
        file.Status = "Ready";
        await db.SaveChangesAsync();
        var p = await Create(student, "Discussion", null, f.Id);
        await Reject(new CreatePostCommand(id, student, "Discussion", null, null, [f.Id]), 400);
        await Reject(new RemovePostAttachmentCommand(id, student, p, f.Id), 400);
        Assert.Equal(f, Assert.Single((await sender.Send(new GetPostDetailQuery(id, teacher, p))).Attachments));
        await Reject(new DownloadPostAttachmentQuery(id, student with { UserId = Guid.NewGuid() }, p, f.Id), 404);
        Assert.Equal("https://r2.example/download", await sender.Send(new DownloadPostAttachmentQuery(id, teacher, p, f.Id)));
        await sender.Send(new DeletePostCommand(id, student, p));
        await Reject(new DownloadPostAttachmentQuery(id, teacher, p, f.Id), 404);
        db.PublishPosts = true;
        await Cleanup();
        Assert.Empty(db.ClassPostAttachments);
    }

    [Fact]
    public async Task All_post_actions_use_the_authenticated_teacher()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(AccessTokenDefaults.SubjectClaim, teacher.UserId.ToString()),
            new Claim(ClaimTypes.Role, "Teacher")
        ], "Bearer"));
        var api = new ClassPostsController(sender)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }
        };
        static FormFile Pdf() => new(new MemoryStream([1]), 0, 1, "file", "lesson.pdf")
        {
            Headers = new HeaderDictionary(), ContentType = "application/pdf"
        };
        var discard = await api.Upload(id, Pdf(), default);
        Assert.IsType<NoContentResult>(await api.Discard(id, discard.Id, default));
        var file = await api.Upload(id, Pdf(), default);
        Assert.IsType<CreatedAtActionResult>(await api.Create(id, new("Announcement", null, "News", [file.Id]), default));
        var post = Assert.Single((await api.List(id, default)).Items);
        Assert.Equal(teacher.UserId, post.AuthorId);
        var p = post.Id;
        Assert.IsType<NoContentResult>(await api.Update(id, p, new(null, "Updated"), default));
        Assert.IsType<NoContentResult>(await api.Pin(id, p, new(true), default));
        Assert.IsType<OkObjectResult>(await api.Download(id, p, file.Id, default));
        Assert.IsType<NoContentResult>(await api.Remove(id, p, file.Id, default));
        Assert.True((await api.AddHeart(id, p, default)).IsHeartedByMe);
        Assert.False((await api.RemoveHeart(id, p, default)).IsHeartedByMe);
        Assert.Equal(201, Assert.IsType<ObjectResult>(await api.Reply(id, p, new("Reply"), default)).StatusCode);
        var reply = Assert.Single((await api.Replies(id, p, default)).Items);
        Assert.Equal(teacher.UserId, reply.AuthorId);
        Assert.IsType<NoContentResult>(await api.EditReply(id, p, reply.Id, new("Edited"), default));
        Assert.IsType<NoContentResult>(await api.Permission(id, p, new(false), default));
        Assert.IsType<NoContentResult>(await api.DeleteReply(id, p, reply.Id, default));
        var detail = await api.Detail(id, p, default);
        Assert.Equal(("Updated", true, false, 0), (detail.Content, detail.IsPinned, detail.AllowReplies, detail.ReplyCount));
        Assert.IsType<NoContentResult>(await api.Delete(id, p, default));
    }

    private Task Cleanup() => new PostAttachmentCleanupJob(db, storage,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<PostAttachmentCleanupJob>.Instance).ScanAsync(default);

    [Fact]
    public async Task Discard_and_expiry_leave_current_ready_files_intact()
    {
        async Task<Guid> Upload() => (await sender.Send(new UploadPostAttachmentCommand(
            id, student, "x.mp4", "video/mp4", 1, new MemoryStream([1])))).Id;
        var expired = await Upload();
        var discard = await Upload();
        var keep = await Upload();
        db.ClassPostAttachments.Single(x => x.Id == expired).CreatedAt = DateTime.UtcNow.AddDays(-2);
        await db.SaveChangesAsync();
        await Reject(new DiscardPostAttachmentCommand(id, teacher, discard), 404);
        await sender.Send(new DiscardPostAttachmentCommand(id, student, discard));
        await Reject(new CreatePostCommand(id, student, "Discussion", null, null, [expired]), 400);
        db.PublishPosts = true;
        await Cleanup();
        Assert.Equal(keep, Assert.Single(db.ClassPostAttachments).Id);
    }

    [Fact]
    public async Task Removing_an_attachment_revokes_download_without_deleting_text()
    {
        var file = await sender.Send(new UploadPostAttachmentCommand(id, teacher, "x.doc", "application/msword", 1, new MemoryStream([1])));
        var p = await Create(teacher, "Announcement", "Text", file.Id);
        await Reject(new RemovePostAttachmentCommand(id, student, p, file.Id), 403);
        await sender.Send(new RemovePostAttachmentCommand(id, teacher, p, file.Id));
        await Reject(new DownloadPostAttachmentQuery(id, student, p, file.Id), 404);
        Assert.Empty((await sender.Send(new GetPostDetailQuery(id, student, p))).Attachments);
    }

    [Fact]
    public async Task Students_cannot_modify_others_or_reparent_replies()
    {
        var p = await Create(teacher);
        var otherPost = await Create(student);
        await Reject(new UpdatePostCommand(id, student, p, null, "Edited"), 403);
        await Reject(new DeletePostCommand(id, student, p), 403);
        var reply = await sender.Send(new CreatePostReplyCommand(id, teacher, p, "First"));
        await Reject(new DeletePostReplyCommand(id, student, p, reply), 403);
        await Reject(new UpdatePostReplyCommand(id, student, p, reply, "Edited"), 403);
        await Reject(new DeletePostReplyCommand(id, admin, otherPost, reply), 404);
        await sender.Send(new DeletePostReplyCommand(id, teacher, p, reply));
        Assert.Empty((await sender.Send(new GetPostRepliesQuery(id, student, p, 1, 20))).Items);
    }

    private sealed class FakeStorage : IObjectStorageService
    {
        public string? LastUploadedKey { get; private set; }
        public Task UploadAsync(string objectKey, Stream content, string contentType,
            CancellationToken cancellationToken = default)
        {
            LastUploadedKey = objectKey;
            return Task.CompletedTask;
        }

        public Task<string> GenerateUploadUrlAsync(string objectKey, string contentType,
            TimeSpan expiration, CancellationToken cancellationToken = default)
        {
            LastUploadedKey = objectKey;
            return Task.FromResult("https://r2.example/upload");
        }
        public Task<string> GenerateReadUrlAsync(string objectKey, TimeSpan expiration,
            CancellationToken cancellationToken = default) => Task.FromResult("https://r2.example/read");
        public Task<string> GenerateDownloadUrlAsync(string objectKey, string fileName, TimeSpan expiration,
            CancellationToken cancellationToken = default) => Task.FromResult("https://r2.example/download");
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
