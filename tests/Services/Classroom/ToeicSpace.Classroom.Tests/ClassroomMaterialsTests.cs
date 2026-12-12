using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.ListClassroomMaterials;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassroomMaterialsTests
{
    [Fact]
    public async Task Student_lists_only_published_materials_for_an_enrolled_class()
    {
        await using var db = NewDb();
        var studentId = Guid.NewGuid();
        var classroom = AddClass(db);
        db.ClassEnrollments.Add(new ClassEnrollment
        {
            ClassId = classroom.Id, StudentId = studentId, Status = EnrollmentStatus.Active,
            EnrolledAt = DateTime.UtcNow, EnrolledBy = Guid.NewGuid()
        });
        db.ClassroomMaterials.AddRange(
            new ClassroomMaterial { ClassId = classroom.Id, Title = "Published", Kind = "Link", ExternalUrl = "https://example.com", Status = "Published" },
            new ClassroomMaterial { ClassId = classroom.Id, Title = "Draft", Kind = "Link", ExternalUrl = "https://example.com", Status = "Draft" });
        await db.SaveChangesAsync();

        var storage = new FakeStorage();
        using var services = Services(db, storage);
        var controller = Controller(services, studentId, "User");
        var result = await controller.List(classroom.Id, null, default);

        Assert.Equal("Published", Assert.Single(result).Title);
    }

    [Fact]
    public async Task Material_detail_checks_parent_visibility_and_current_enrollment()
    {
        await using var db = NewDb();
        var studentId = Guid.NewGuid();
        var classroom = AddClass(db);
        var other = AddClass(db);
        var enrollment = new ClassEnrollment { ClassId = classroom.Id, StudentId = studentId };
        var published = new ClassroomMaterial { ClassId = classroom.Id, Kind = "Link", Status = "Published" };
        var draft = new ClassroomMaterial { ClassId = classroom.Id, Kind = "Link", Status = "Draft" };
        var foreign = new ClassroomMaterial { ClassId = other.Id, Kind = "Link", Status = "Published" };
        db.ClassEnrollments.Add(enrollment);
        db.ClassroomMaterials.AddRange(published, draft, foreign);
        await db.SaveChangesAsync();
        using var services = Services(db, new FakeStorage());
        var controller = Controller(services, studentId, "User");

        Assert.Equal(published.Id, (await controller.Get(classroom.Id, published.Id, default)).Id);
        await Assert.ThrowsAsync<ClassRuleException>(() => controller.Get(classroom.Id, draft.Id, default));
        await Assert.ThrowsAsync<ClassRuleException>(() => controller.Get(classroom.Id, foreign.Id, default));
        await Assert.ThrowsAsync<ClassRuleException>(() => controller.GetDownloadUrl(other.Id, foreign.Id, default));

        enrollment.Status = EnrollmentStatus.Withdrawn;
        enrollment.WithdrawnAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ClassRuleException>(() => controller.Get(classroom.Id, published.Id, default));
    }

    [Fact]
    public async Task Teacher_can_upload_only_to_a_class_they_are_assigned_to()
    {
        await using var db = NewDb();
        var teacherId = Guid.NewGuid();
        var classroom = AddClass(db);
        var anotherClass = AddClass(db);
        db.ClassInstructors.Add(new ClassInstructor
        {
            ClassId = classroom.Id, TeacherId = teacherId, AssignedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var storage = new FakeStorage();
        using var services = Services(db, storage);
        var controller = Controller(services, teacherId, "Teacher");

        var bytes = new byte[1024];
        var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "lesson.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };
        var upload = await controller.Upload(classroom.Id, file, default);

        Assert.StartsWith($"classroom/{classroom.Id:D}/", upload.ObjectKey);
        Assert.Equal(upload.ObjectKey, storage.LastUploadedKey);
        var forbidden = await Assert.ThrowsAsync<ClassRuleException>(() => controller.Upload(anotherClass.Id, file, default));
        Assert.Equal(403, forbidden.StatusCode);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Teacher")]
    [InlineData("User")]
    public async Task Deleted_class_blocks_all_nine_material_actions_before_storage(string role)
    {
        await using var db = NewDb();
        var c = AddClass(db);
        var user = Guid.NewGuid();
        c.Status = ClassStatus.Deleted;
        db.ClassInstructors.Add(new ClassInstructor { ClassId = c.Id, TeacherId = user });
        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = c.Id, StudentId = user, Status = EnrollmentStatus.Active });
        var item = new ClassroomMaterial
        {
            ClassId = c.Id, Title = "Original", Kind = "File", Status = "Published",
            ObjectKey = $"classroom/{c.Id:D}/lesson.pdf", FileName = "lesson.pdf", ContentType = "application/pdf", SizeBytes = 1
        };
        db.ClassroomMaterials.Add(item);
        await db.SaveChangesAsync();
        var storage = new FakeStorage();
        using var services = Services(db, storage);
        var api = Controller(services, user, role);
        var body = new ClassroomMaterialRequest("Changed", null, "Link", null, null, null, null, null, "https://example.com", "Draft");
        var edit = new ClassroomMaterialEditRequest("Changed", null, null, "Link", null, null, null, null, body.ExternalUrl, "Draft");

        Func<Task>[] operations =
        [
            () => api.List(c.Id, null, default),
            () => api.Get(c.Id, item.Id, default),
            () => api.GetDownloadUrl(c.Id, item.Id, default),
            () => api.Upload(c.Id, UploadFile("application/pdf"), default),
            () => api.Create(c.Id, body, default),
            () => api.Update(c.Id, item.Id, body, default),
            () => api.Edit(c.Id, item.Id, edit, default),
            () => api.SetStatus(c.Id, item.Id, new("Draft"), default),
            () => api.Delete(c.Id, item.Id, default)
        ];
        foreach (var operation in operations)
        {
            var ex = await Assert.ThrowsAsync<ClassRuleException>(operation);
            Assert.Equal((404, "class_not_found"), (ex.StatusCode, ex.Code));
        }
        Assert.Null(storage.LastUploadedKey);
        Assert.Equal(0, storage.SignedUrls);
        Assert.False(db.ChangeTracker.HasChanges());
        Assert.Equal("Original", Assert.Single(db.ClassroomMaterials).Title);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Teacher")]
    public async Task Staff_can_manage_materials_and_invalid_files_still_fail(string role)
    {
        await using var db = NewDb();
        var c = AddClass(db);
        var user = Guid.NewGuid();
        if (role == "Teacher") db.ClassInstructors.Add(new ClassInstructor { ClassId = c.Id, TeacherId = user });
        await db.SaveChangesAsync();
        var storage = new FakeStorage();
        using var services = Services(db, storage);
        var api = Controller(services, user, role);
        var invalid = await Assert.ThrowsAsync<ClassRuleException>(() => api.Upload(c.Id, UploadFile("application/msword"), default));
        Assert.Equal((400, "invalid_material_file"), (invalid.StatusCode, invalid.Code));
        Assert.Null(storage.LastUploadedKey);
        var upload = await api.Upload(c.Id, UploadFile("application/pdf"), default);
        var body = new ClassroomMaterialRequest("Lesson", null, "File", null, upload.ObjectKey, upload.FileName,
            upload.ContentType, upload.SizeBytes, null, "Draft");
        var created = await api.Create(c.Id, body, default);
        Assert.IsType<CreatedAtActionResult>(created.Result);
        var item = Assert.Single(db.ClassroomMaterials);
        Assert.Equal(user, item.CreatedBy);
        Assert.Equal("Draft", (await api.Get(c.Id, item.Id, default)).Status);
        Assert.Equal("New", (await api.Update(c.Id, item.Id, body with { Title = "New" }, default)).Title);
        Assert.Equal("Edited", (await api.Edit(c.Id, item.Id,
            new("Edited", null, null, "File", null, null, null, null, null, "Draft"), default)).Title);
        Assert.Equal("Published", (await api.SetStatus(c.Id, item.Id, new("Published"), default)).Status);
        Assert.IsType<NoContentResult>(await api.Delete(c.Id, item.Id, default));
        Assert.Empty(db.ClassroomMaterials);
    }

    [Fact]
    public async Task Draft_and_inactive_membership_never_issue_download_urls()
    {
        await using var db = NewDb();
        var c = AddClass(db);
        var user = Guid.NewGuid();
        var enrollment = new ClassEnrollment { ClassId = c.Id, StudentId = user, Status = EnrollmentStatus.Active };
        var file = new ClassroomMaterial { ClassId = c.Id, Title = "Lesson", Kind = "File",
            ObjectKey = "private", FileName = "a.pdf", Status = "Draft" };
        db.AddRange(enrollment, file);
        await db.SaveChangesAsync();
        var storage = new FakeStorage();
        using var services = Services(db, storage);
        var api = Controller(services, user, "User");
        async Task Forbidden(ClassroomMaterialsController caller)
        {
            var ex = await Assert.ThrowsAsync<ClassRuleException>(() => caller.GetDownloadUrl(c.Id, file.Id, default));
            Assert.Equal((403, "forbidden_material"), (ex.StatusCode, ex.Code));
        }
        await Forbidden(api);
        file.Status = "Published";
        await db.SaveChangesAsync();
        await Forbidden(Controller(services, user, "Teacher"));
        await Forbidden(Controller(services, Guid.NewGuid(), "User"));
        Assert.Equal(0, storage.SignedUrls);
        Assert.Equal("https://r2.example/download", (await api.GetDownloadUrl(c.Id, file.Id, default)).DownloadUrl);
        enrollment.WithdrawnAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await Forbidden(api);
        enrollment.WithdrawnAt = null;
        enrollment.Status = EnrollmentStatus.Withdrawn;
        await db.SaveChangesAsync();
        await Forbidden(api);
        Assert.Equal(1, storage.SignedUrls);
    }

    private static FormFile UploadFile(string mime) => new(new MemoryStream([1]), 0, 1, "file", "lesson.pdf")
    {
        Headers = new HeaderDictionary(), ContentType = mime
    };

    private static ClassroomDbContext NewDb() => new(new DbContextOptionsBuilder<ClassroomDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Class AddClass(ClassroomDbContext db)
    {
        var classroom = new Class { Code = Guid.NewGuid().ToString("N"), Name = "Learning class" };
        db.Classes.Add(classroom);
        return classroom;
    }

    private static ServiceProvider Services(ClassroomDbContext db, IObjectStorageService storage) =>
        new ServiceCollection()
            .AddLogging()
            .AddMediatR(config =>
                config.RegisterServicesFromAssembly(typeof(ListClassroomMaterialsQuery).Assembly))
            .AddSingleton(new ClassAccessService(new ClassRepository(db), new EnrollmentRepository(db)))
            .AddSingleton<IClassroomMaterialRepository>(new ClassroomMaterialRepository(db))
            .AddSingleton<IUnitOfWork>(new UnitOfWork(db))
            .AddSingleton(storage)
            .BuildServiceProvider();

    private static ClassroomMaterialsController Controller(IServiceProvider services, Guid userId, string role)
    {
        var controller = new ClassroomMaterialsController(
            services.GetRequiredService<MediatR.ISender>());
        var identity = new ClaimsIdentity([
            new Claim(AccessTokenDefaults.SubjectClaim, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], "test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    private sealed class FakeStorage : IObjectStorageService
    {
        public int SignedUrls { get; private set; }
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
            CancellationToken cancellationToken = default)
        {
            SignedUrls++;
            return Task.FromResult("https://r2.example/read");
        }
        public Task<string> GenerateDownloadUrlAsync(string objectKey, string fileName, TimeSpan expiration,
            CancellationToken cancellationToken = default)
        {
            SignedUrls++;
            return Task.FromResult("https://r2.example/download");
        }
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
