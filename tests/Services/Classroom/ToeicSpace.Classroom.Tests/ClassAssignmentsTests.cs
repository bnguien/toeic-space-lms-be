using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetPracticePool;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Text;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Application;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.ChangeAssignmentStatus;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.CreateAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Commands.UpdateAssignment;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetAssignmentLaunchUrl;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetClassAssignments;
using ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetMyClassAssignments;
using ToeicSpace.Classroom.Application.Features.Classes.Commands.SetClassPaused;
using ToeicSpace.Classroom.Application.Features.Classes.Commands.UpdateClassInfo;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Services.Assessment;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassAssignmentsTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Teacher_creates_assignment_with_source_snapshot_and_students_see_it_once_published()
    {
        await using var fixture = await Fixture.CreateAsync();

        var created = await fixture.CreateAsync(fixture.TeacherId);
        Assert.Equal(AssignmentStatus.Draft, created.Status);
        Assert.Equal("ETS 2024 Test 1", created.SourceTitle);
        Assert.Equal(200, created.QuestionCount);
        Assert.Equal(DateTimeKind.Utc, created.AvailableFrom.Kind);
        Assert.Empty(await fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId)));

        await fixture.Send(new ChangeAssignmentStatusCommand
        {
            Status = AssignmentStatus.Published, ClassId = fixture.ClassId, AssignmentId = created.Id,
            ActorId = fixture.TeacherId
        });

        var visible = Assert.Single(await fixture.Send(new GetMyClassAssignmentsQuery(fixture.StudentId, fixture.ClassId)));
        Assert.True(visible.IsOpen);
        var notice = Assert.Single(fixture.ActivityEvents(), e => e.Activity == LmsActivity.AssignmentPublished);
        Assert.Equal([fixture.StudentId], notice.RecipientIds);
        Assert.Equal(fixture.ClassId, notice.RelatedEntityId);
    }

    [Fact]
    public async Task Teacher_of_another_class_cannot_manage_or_read_assignments()
    {
        await using var fixture = await Fixture.CreateAsync();

        var create = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.CreateAsync(Guid.NewGuid()));
        Assert.Equal(403, create.StatusCode);
        var list = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetClassAssignmentsQuery(fixture.ClassId, Guid.NewGuid(), false)));
        Assert.Equal("forbidden_class", list.Code);
    }

    [Fact]
    public async Task Unpublished_or_missing_source_is_rejected()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Catalog.Published = false;

        var error = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.CreateAsync(fixture.TeacherId));
        Assert.Equal("assignment_source_unavailable", error.Code);
    }

    [Fact]
    public async Task Due_date_must_follow_the_available_date()
    {
        await using var fixture = await Fixture.CreateAsync();

        var error = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.CreateAsync(fixture.TeacherId, Now.AddDays(2), Now.AddDays(1)));
        Assert.Equal("validation_error", error.Code);
    }

    [Fact]
    public async Task Source_of_a_published_assignment_is_locked()
    {
        await using var fixture = await Fixture.CreateAsync();
        var created = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);

        var error = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(new UpdateAssignmentCommand
        {
            Title = created.Title, Kind = AssignmentKind.PracticeSet, SourceId = Guid.NewGuid(),
            AvailableFrom = created.AvailableFrom, DueAt = created.DueAt,
            ClassId = fixture.ClassId, AssignmentId = created.Id, ActorId = fixture.TeacherId
        }));
        Assert.Equal("assignment_source_locked", error.Code);
    }

    [Fact]
    public async Task Launch_url_requires_enrollment_and_an_open_assignment()
    {
        await using var fixture = await Fixture.CreateAsync();
        var open = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);
        var later = await fixture.CreateAsync(fixture.TeacherId, Now.AddDays(1), Now.AddDays(3), AssignmentStatus.Published);

        var launch = await fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, open.Id));
        Assert.Equal($"https://practice.example.test/practice/tests/{fixture.Catalog.SourceId:D}/exam", launch.Url);

        var notOpen = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, later.Id)));
        Assert.Equal("assignment_not_open", notOpen.Code);

        var outsider = await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(Guid.NewGuid(), fixture.ClassId, open.Id)));
        Assert.Equal(404, outsider.StatusCode);
    }

    [Fact]
    public async Task Teacher_pauses_their_class_which_blocks_new_work_and_attempts_until_resumed()
    {
        await using var fixture = await Fixture.CreateAsync();
        var open = await fixture.CreateAsync(fixture.TeacherId, status: AssignmentStatus.Published);

        var paused = await fixture.Send(new SetClassPausedCommand(fixture.ClassId, fixture.TeacherId, false, true));
        Assert.Equal(ClassStatus.Paused, paused.Class.Status);
        Assert.Equal("invalid_state",
            (await Assert.ThrowsAsync<ClassRuleException>(() => fixture.CreateAsync(fixture.TeacherId))).Code);
        Assert.Equal("assignment_not_open", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, open.Id)))).Code);
        Assert.Equal(409, (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new SetClassPausedCommand(fixture.ClassId, fixture.TeacherId, false, true)))).StatusCode);
        Assert.Contains(fixture.ActivityEvents(), e => e.Activity == LmsActivity.ClassPaused);

        var resumed = await fixture.Send(new SetClassPausedCommand(fixture.ClassId, fixture.TeacherId, false, false));
        Assert.Equal(ClassStatus.Active, resumed.Class.Status);
        Assert.NotNull(await fixture.Send(new GetAssignmentLaunchUrlQuery(fixture.StudentId, fixture.ClassId, open.Id)));
    }

    [Fact]
    public async Task Teacher_renames_their_class_but_not_another_teachers_class()
    {
        await using var fixture = await Fixture.CreateAsync();

        var updated = await fixture.Send(new UpdateClassInfoCommand
        {
            Name = "  TOEIC 650+ tối T2-T4 ", Description = "Lớp buổi tối",
            ClassId = fixture.ClassId, ActorId = fixture.TeacherId
        });
        Assert.Equal(("TOEIC 650+ tối T2-T4", "TOEIC-650"), (updated.Class.Name, updated.Class.Code));

        var stranger = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(
            new SetClassPausedCommand(fixture.ClassId, Guid.NewGuid(), false, true)));
        Assert.Equal(403, stranger.StatusCode);
    }

    [Fact]
    public async Task Practice_is_drawn_from_questions_the_class_has_not_been_given()
    {
        await using var fixture = await Fixture.CreateAsync();
        CreateAssignmentCommand Practice(int count) => new()
        {
            Title = "Luyện Part 5", Kind = AssignmentKind.PracticeSet, AvailableFrom = Now,
            Practice = new PracticeDrawInput(5, [2, 3], count), ClassId = fixture.ClassId, ActorId = fixture.TeacherId
        };

        var first = await fixture.Send(Practice(20));
        await fixture.CreateAsync(fixture.TeacherId);
        var second = await fixture.Send(Practice(30));

        Assert.Equal((AssignmentKind.PracticeSet, 30), (second.Kind, second.QuestionCount));
        Assert.Empty(fixture.Catalog.Draws[0]);
        Assert.Equal([first.SourceId], fixture.Catalog.Draws[1]);

        await fixture.Send(new GetPracticePoolQuery(fixture.ClassId, 5, [3], fixture.TeacherId, false));
        var expectedExcluded = new[] { first.SourceId, second.SourceId };
        Assert.Equal(expectedExcluded.Order(), fixture.Catalog.PoolExcluded.Order());

        // Assessment draws 5-200 questions.
        foreach (var count in new[] { 3, 201 })
            Assert.Equal("validation_error", (await Assert.ThrowsAsync<ClassRuleException>(() =>
                fixture.Send(Practice(count)))).Code);
        Assert.Equal("validation_error", (await Assert.ThrowsAsync<ClassRuleException>(() =>
            fixture.Send(new CreateAssignmentCommand
            {
                Title = "Luyện", Kind = AssignmentKind.PracticeSet, AvailableFrom = Now,
                ClassId = fixture.ClassId, ActorId = fixture.TeacherId
            }))).Code);
    }

    [Fact]
    public async Task A_drawn_practice_keeps_its_questions()
    {
        await using var fixture = await Fixture.CreateAsync();
        var draft = await fixture.Send(new CreateAssignmentCommand
        {
            Title = "Luyện Part 6", Kind = AssignmentKind.PracticeSet, AvailableFrom = Now,
            Practice = new PracticeDrawInput(6, null, 10), ClassId = fixture.ClassId, ActorId = fixture.TeacherId
        });

        var renamed = await fixture.Send(new UpdateAssignmentCommand
        {
            Title = "Luyện Part 6 tuần 2", Kind = draft.Kind, SourceId = draft.SourceId, AvailableFrom = Now,
            ClassId = fixture.ClassId, AssignmentId = draft.Id, ActorId = fixture.TeacherId
        });
        Assert.Equal(("Luyện Part 6 tuần 2", draft.SourceId), (renamed.Title, renamed.SourceId));

        var swap = await Assert.ThrowsAsync<ClassRuleException>(() => fixture.Send(new UpdateAssignmentCommand
        {
            Title = draft.Title, Kind = AssignmentKind.PracticeSet, SourceId = Guid.NewGuid(), AvailableFrom = Now,
            ClassId = fixture.ClassId, AssignmentId = draft.Id, ActorId = fixture.TeacherId
        }));
        Assert.Equal("practice_redraw_required", swap.Code);
    }

    [Fact]
    public void Without_a_practice_app_the_launch_link_is_an_lms_path()
    {
        var links = new PracticeAppLinks(Options.Create(new PracticeAppOptions()));
        var id = Guid.NewGuid();
        Assert.Equal($"/practice/tests/{id:D}/exam", links.Launch(AssignmentKind.Test, id));
        Assert.Equal($"/practice/parts/{id:D}", links.Launch(AssignmentKind.PracticeSet, id));
    }

    [Fact]
    public async Task Catalog_client_reads_tests_and_practice_sets_and_treats_404_as_unpublished()
    {
        var id = Guid.NewGuid();
        var test = Client(HttpStatusCode.OK, $$"""{"id":"{{id}}","title":" Test A ","questionCount":200,"durationMinutes":120}""");
        var set = Client(HttpStatusCode.OK, $$"""{"id":"{{id}}","title":"Part 5","items":[{},{},{}],"durationMinutes":15}""");
        var missing = Client(HttpStatusCode.NotFound, "");

        Assert.Equal(new AssessmentSourceDto(AssignmentKind.Test, id, "Test A", 200, 120),
            await test.GetPublishedSourceAsync(AssignmentKind.Test, id, default));
        Assert.Equal(3, (await set.GetPublishedSourceAsync(AssignmentKind.PracticeSet, id, default))!.QuestionCount);
        Assert.Null(await missing.GetPublishedSourceAsync(AssignmentKind.Test, id, default));

        var down = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Client(HttpStatusCode.InternalServerError, "").GetPublishedSourceAsync(AssignmentKind.Test, id, default));
        Assert.Equal(503, down.StatusCode);
    }

    [Fact]
    public async Task Catalog_client_draws_as_the_teacher_and_reports_a_short_pool()
    {
        var id = Guid.NewGuid();
        var handler = new StubHandler(HttpStatusCode.Created,
            $$"""{"id":"{{id}}","title":"Luyện Part 5","items":[{},{}],"durationMinutes":2}""");
        var drawn = await Client(handler, "Bearer teacher-token")
            .DrawPracticeSetAsync("Luyện Part 5", new PracticeDrawInput(5, [2], 5), [Guid.NewGuid()], default);

        Assert.Equal(new AssessmentSourceDto(AssignmentKind.PracticeSet, id, "Luyện Part 5", 2, 2), drawn);
        Assert.Equal("http://assessment-api:8080/api/v1/practice-sets/draws", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer teacher-token", handler.Request.Headers.Authorization!.ToString());
        Assert.Contains("\"part\":\"Part5\"", handler.Body);

        var pool = await Client(HttpStatusCode.OK, """{"available":12,"levels":[{"level":2,"targetScore":550,"available":7}]}""")
            .GetPracticePoolAsync(5, [2], [], default);
        Assert.Equal((12, 7), (pool.Available, pool.Levels[0].Available));

        var shortPool = await Assert.ThrowsAsync<ClassRuleException>(() =>
            Client(HttpStatusCode.Conflict, """{"code":"practice_pool_short"}""")
                .DrawPracticeSetAsync("x", new PracticeDrawInput(5, null, 50), [], default));
        Assert.Equal(("practice_pool_short", 409), (shortPool.Code, shortPool.StatusCode));
    }

    private static AssessmentCatalogClient Client(HttpStatusCode status, string body) =>
        Client(new StubHandler(status, body));

    private static AssessmentCatalogClient Client(StubHandler handler, string? authorization = null)
    {
        var context = new DefaultHttpContext();
        if (authorization is not null) context.Request.Headers.Authorization = authorization;
        return new(new HttpClient(handler),
            Options.Create(new AssessmentOptions { BaseUrl = "http://assessment-api:8080/" }),
            new HttpContextAccessor { HttpContext = context },
            NullLogger<AssessmentCatalogClient>.Instance);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class FakeCatalog : IAssessmentCatalogClient
    {
        public Guid SourceId { get; } = Guid.NewGuid();
        public bool Published { get; set; } = true;

        public List<IReadOnlyCollection<Guid>> Draws { get; } = [];
        public IReadOnlyCollection<Guid> PoolExcluded { get; private set; } = [];

        public Task<AssessmentSourceDto?> GetPublishedSourceAsync(AssignmentKind kind, Guid sourceId, CancellationToken ct) =>
            Task.FromResult(Published ? new AssessmentSourceDto(kind, sourceId, "ETS 2024 Test 1", 200, 120) : null);

        public Task<PracticePoolDto> GetPracticePoolAsync(int part, IReadOnlyList<int> levels,
            IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
        {
            PoolExcluded = usedSetIds.ToList();
            return Task.FromResult(new PracticePoolDto(100, []));
        }

        public Task<AssessmentSourceDto> DrawPracticeSetAsync(string title, PracticeDrawInput draw,
            IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
        {
            Draws.Add(usedSetIds.ToList());
            return Task.FromResult(new AssessmentSourceDto(AssignmentKind.PracticeSet, Guid.NewGuid(), title, draw.Count, 15));
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly AsyncServiceScope scope;

        private Fixture(ServiceProvider provider, FakeCatalog catalog)
        {
            this.provider = provider;
            Catalog = catalog;
            scope = provider.CreateAsyncScope();
        }

        public Guid ClassId { get; } = Guid.NewGuid();
        public Guid TeacherId { get; } = Guid.NewGuid();
        public Guid StudentId { get; } = Guid.NewGuid();

        /// <summary>The instance the handlers resolve.</summary>
        public FakeCatalog Catalog { get; }

        private ClassroomDbContext Db => scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();

        public static async Task<Fixture> CreateAsync()
        {
            var services = new ServiceCollection();
            var catalog = new FakeCatalog();
            services.AddLogging();
            services.AddApplicationServices();
            services.AddDbContext<ClassroomDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
            services.AddScoped<IClassRepository, ClassRepository>();
            services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
            services.AddScoped<ITeacherReadRepository, TeacherReadRepository>();
            services.AddScoped<IStudentReadRepository, StudentReadRepository>();
            services.AddScoped<IClassAssignmentRepository, ClassAssignmentRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddSingleton<IAssessmentCatalogClient>(catalog);
            services.AddSingleton<IPracticeAppLinks>(new PracticeAppLinks(
                Options.Create(new PracticeAppOptions { BaseUrl = "https://practice.example.test/" })));
            services.AddSingleton<TimeProvider>(new FixedClock());

            var fixture = new Fixture(services.BuildServiceProvider(), catalog);
            await fixture.SeedAsync();
            return fixture;
        }

        private async Task SeedAsync()
        {
            Db.Classes.Add(new Class
            {
                Id = ClassId, Code = "TOEIC-650", Name = "TOEIC 650+", Status = ClassStatus.Active,
                StartDate = new DateOnly(2026, 11, 1), EndDate = new DateOnly(2027, 1, 31),
                CreatedAt = Now, UpdatedAt = Now
            });
            Db.ClassInstructors.Add(new ClassInstructor { ClassId = ClassId, TeacherId = TeacherId, AssignedAt = Now });
            // Resuming re-runs the activation checks, which read the synchronized teacher.
            Db.Teachers.Add(new TeacherReadModel
            {
                TeacherId = TeacherId, Name = "Giáo viên", Email = "teacher@demo.test", Role = "Teacher",
                Status = "Active", IsEligible = true, Version = 1, SynchronizedAt = Now
            });
            Db.ClassEnrollments.Add(new ClassEnrollment { ClassId = ClassId, StudentId = StudentId, EnrolledAt = Now });
            Db.SuppressActivityEvents = true;
            await Db.SaveChangesAsync();
            Db.SuppressActivityEvents = false;
        }

        public Task<ClassAssignmentDto> CreateAsync(Guid actorId, DateTime? availableFrom = null, DateTime? dueAt = null,
            AssignmentStatus status = AssignmentStatus.Draft) =>
            Send(new CreateAssignmentCommand
            {
                Title = "Bài tập tuần 1", Kind = AssignmentKind.Test, SourceId = Catalog.SourceId,
                AvailableFrom = availableFrom ?? Now.AddHours(-1), DueAt = dueAt ?? Now.AddDays(7), Status = status,
                ClassId = ClassId, ActorId = actorId
            });

        public Task<T> Send<T>(IRequest<T> request) => scope.ServiceProvider.GetRequiredService<ISender>().Send(request);

        public IReadOnlyList<LmsActivityIntegrationEvent> ActivityEvents() =>
            Db.Set<LmsOutboxMessage>().AsNoTracking().AsEnumerable()
                .Where(x => x.Contract == nameof(LmsActivityIntegrationEvent))
                .Select(x => JsonSerializer.Deserialize<LmsActivityIntegrationEvent>(x.Payload)!)
                .ToArray();

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
        }
    }
}
