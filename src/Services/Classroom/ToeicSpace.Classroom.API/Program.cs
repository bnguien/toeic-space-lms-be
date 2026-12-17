using ToeicSpace.BuildingBlocks.Security.Agents;
using ToeicSpace.Classroom.API.Hubs;
using System.Text.Json.Serialization;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using ToeicSpace.BuildingBlocks.Security.Extensions;
using ToeicSpace.Classroom.API.Middlewares;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application;
using ToeicSpace.Classroom.Infrastructure;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;

var seedClassroomDemo = args.Contains("--seed-classroom-demo", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(x => x != "--seed-classroom-demo").ToArray());
builder.Services.AddInfrastructureServices(builder.Configuration, !seedClassroomDemo);
builder.Services.AddApplicationServices();
if (!seedClassroomDemo)
{
    builder.Services.AddExceptionHandler<ClassroomExceptionHandler>();
    builder.Services.AddProblemDetails();
    builder.Services.AddKestrelHardening();
    builder.Services.AddTrustedForwardedHeaders(builder.Configuration);
    builder.Services.AddToeicSpaceJwtAuthentication(builder.Configuration);
    builder.AddClassroomHub();
    builder.AddMessagingHub();
    MessagingRateLimitAttribute.AddMessagingRateLimits(builder.Services, builder.Configuration);
    AuthorizationPolicies.Register(builder.Services);
    builder.Services.AddControllers(options =>
    {
        if (!ClassroomDbContext.PostsEnabled(builder.Environment))
            options.Conventions.Add(new PostPreviewConvention());
    }).AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Identity access token."
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
    });
}
var app = builder.Build();
if (seedClassroomDemo)
{
    if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
        throw new InvalidOperationException("--seed-classroom-demo is permitted only in Development or Testing.");

    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
    db.SuppressActivityEvents = true;
    await db.Database.MigrateAsync();
    var report = await scope.ServiceProvider.GetRequiredService<ClassroomDemoSeeder>().SeedAsync();
    Console.WriteLine($"Classroom demo seed complete: {report.Centers} centers, {report.Rooms} rooms, " +
        $"{report.Classes} classes, {report.Enrollments} active enrollments, {report.Schedules} schedules, " +
        $"{report.Sessions} sessions. Created primary demo records: {report.CreatedPrimaryRecords}; reused records: {report.ReusedRecords}; " +
        $"existing recurring occurrences skipped: {report.SkippedOccurrences}.");
    return;
}
app.Services.GetRequiredService<Hangfire.IRecurringJobManager>().AddOrUpdate<
    ToeicSpace.Classroom.Infrastructure.Services.GoogleMeet.GoogleMeetProvisioningJob>(
    "classroom-google-meet-reconcile", x => x.ScanAsync(CancellationToken.None), "*/1 * * * *");
app.Services.GetRequiredService<Hangfire.IRecurringJobManager>().AddOrUpdate<
    ToeicSpace.Classroom.Infrastructure.Services.GoogleMeet.GoogleMeetOperations>(
    "classroom-instant-meet-reconcile", x => x.ReconcileInstantMeetingsAsync(CancellationToken.None), "*/1 * * * *");
if (ClassroomDbContext.PostsEnabled(app.Environment))
    app.Services.GetRequiredService<Hangfire.IRecurringJobManager>().AddOrUpdate<
        ToeicSpace.Classroom.Infrastructure.Services.PostAttachmentCleanupJob>(
        "classroom-post-attachment-cleanup", x => x.ScanAsync(CancellationToken.None), "*/15 * * * *");
var classroomTimeZone = app.Services.GetRequiredService<TimeZoneInfo>();
app.Services.GetRequiredService<Hangfire.IRecurringJobManager>().AddOrUpdate<
    ToeicSpace.Classroom.Infrastructure.Services.Gradebook.OverdueAssignmentReminderJob>(
    "classroom-gradebook-overdue-reminders",
    x => x.ScanAsync(CancellationToken.None),
    "0 8 * * *",
    new RecurringJobOptions { TimeZone = classroomTimeZone });
app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapClassroomHub();
app.MapMessagingHub();
app.UseAuthentication();
app.UseAuthorization();
app.UseAgentIdempotency();
app.MapControllers();
app.Run();

public partial class Program;
