using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.API.Controllers;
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
