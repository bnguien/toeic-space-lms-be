using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Classroom.Application.Features.Enrollments.Commands.ImportStudents;
using ToeicSpace.BuildingBlocks.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.BuildingBlocks.Messaging.MassTransit;
using ToeicSpace.Classroom.Infrastructure.Consumers;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Services.Teachers;
using ToeicSpace.Classroom.Infrastructure.Services.Students;
using ToeicSpace.Classroom.Infrastructure.Services.Classes;
using ToeicSpace.Classroom.Infrastructure.Services.Scheduling;
using ToeicSpace.Classroom.Infrastructure.Persistence.Seeding;
using ToeicSpace.Classroom.Application.Features.GoogleMeet;
using ToeicSpace.Classroom.Infrastructure.Services.GoogleMeet;
using ToeicSpace.BuildingBlocks.Storage.Extensions;
using ToeicSpace.Classroom.Infrastructure.Services.StudentWorkspace;
using ToeicSpace.Classroom.Infrastructure.Services.Gradebook;
using ToeicSpace.Classroom.Infrastructure.Services.Assessment;
using ToeicSpace.Classroom.Infrastructure.Security;
using Hangfire;
using Hangfire.MySql;

namespace ToeicSpace.Classroom.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration config, bool enableJobs = true)
    {
        var connection = config.GetConnectionString("ClassroomDatabase")
            ?? throw new InvalidOperationException("ClassroomDatabase connection string is required.");
        services.AddDbContext<ClassroomDbContext>(o => o.UseMySql(connection, new MySqlServerVersion(new Version(8, 4, 0))));
        services.AddCloudflareR2Storage(config);
        services.AddScoped<IClassRepository, ClassRepository>();
        services.AddScoped<IFacilityRepository, FacilityRepository>();
        services.AddScoped<IPostRepository, PostRepository>();
        services.AddMessageEncryption(config);
        services.AddScoped<IMessagingRepository, MessagingRepository>();
        services.AddScoped<IClassroomMaterialRepository, ClassroomMaterialRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ITeacherReadRepository, TeacherReadRepository>();
        services.AddScoped<IStudentReadRepository, StudentReadRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<EnrollmentImportRowProcessor>();
        services.AddScoped<IEnrollmentImportRowExecutor, ScopedEnrollmentImportRowExecutor>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<IStudentConflictDetector, StudentConflictDetector>();
        services.AddScoped<IEnrollmentConflictPreviewService, EnrollmentConflictPreviewService>();
        services.AddScoped<IStudentConflictReadService, StudentConflictReadService>();
        services.AddScoped<ClassSchedulingService>();
        services.AddScoped<IClassSchedulingService>(sp => sp.GetRequiredService<ClassSchedulingService>());
        services.AddScoped<IStudentConflictPreviewService>(sp => sp.GetRequiredService<ClassSchedulingService>());
        services.AddScoped<ClassroomDemoSeeder>();
        services.AddHttpClient("GoogleMeet", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddScoped<GoogleMeetOperations>();
        services.AddScoped<IInstantMeetingProvider>(sp => sp.GetRequiredService<GoogleMeetOperations>());
        services.AddScoped<IInstantMeetingRepository, InstantMeetingRepository>();
        services.AddScoped<IGoogleMeetOperations>(sp => sp.GetRequiredService<GoogleMeetOperations>());
        services.AddScoped<GoogleMeetProvisioningJob>();
        if (enableJobs)
        {
            services.AddHangfire(hangfire => hangfire
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseStorage(new MySqlStorage(connection, new MySqlStorageOptions
                { PrepareSchemaIfNecessary = true, TablesPrefix = "Hangfire" })));
            services.AddHangfireServer();
        }
        services.AddScoped<IEnrollmentImportReader, EnrollmentImportReader>();
        services.AddScoped<IClassroomAnalyticsReader, ClassroomAnalyticsReader>();
        services.AddScoped<IStudentWorkspaceService, StudentWorkspaceService>();
        services.AddScoped<IGradebookDataReader, GradebookDataReader>();
        services.AddScoped<IGradebookPublicationRepository, GradebookPublicationRepository>();
        services.AddScoped<OverdueAssignmentReminderJob>();
        services.AddSingleton<IGradebookExporter, GradebookExporter>();
        if (config.GetValue<bool>("Gradebook:UseMockAssignments"))
            services.AddSingleton<IClassAssignmentSource, MockClassAssignmentSource>();
        else
            services.AddScoped<IClassAssignmentSource, ClassroomClassAssignmentSource>();
        services.AddSingleton(new AssessmentResultsOptions
        {
            BaseUrl = config["Assessment:BaseUrl"],
            InternalApiKey = config["InternalApi:Key"]
        });
        services.AddTransient<AssessmentResilienceHandler>();
        services.AddHttpClient<IAssessmentResultsClient, AssessmentResultsClient>(c => c.Timeout = AssessmentResultsClient.RequestBudget)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<AssessmentResilienceHandler>();
        services.AddScoped<IClassAssignmentRepository, ClassAssignmentRepository>();
        services.AddScoped<IAssignmentWorkRepository, AssignmentWorkRepository>();
        services.AddHttpClient<IAssessmentAssignmentAttemptsClient, AssessmentAssignmentAttemptsClient>(
                client => client.Timeout = AssessmentAssignmentAttemptsClient.StartBudget)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<AssessmentResilienceHandler>();
        services.AddScoped<ITeacherStatsReader, TeacherStatsReader>();
        services.Configure<AssessmentOptions>(config.GetSection(AssessmentOptions.SectionName));
        services.Configure<PracticeAppOptions>(config.GetSection(PracticeAppOptions.SectionName));
        services.AddHttpContextAccessor();
        services.AddHttpClient<IAssessmentCatalogClient, AssessmentCatalogClient>(client =>
            client.Timeout = AssessmentCatalogClient.RequestBudget)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<AssessmentResilienceHandler>();
        services.AddSingleton<IPracticeAppLinks, PracticeAppLinks>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(_ => TimeZoneInfo.FindSystemTimeZoneById(
            config["Classroom:TimeZoneId"] ?? "Asia/Ho_Chi_Minh"));
        services.AddMessagingBus(config, messaging =>
        {
            messaging.AddConsumer<TeacherChangedConsumer>(typeof(TeacherChangedConsumerDefinition));
            messaging.AddConsumer<StudentChangedConsumer>(typeof(StudentChangedConsumerDefinition));
        });
        services.AddSingleton<TeacherSynchronizationRequester>();
        services.AddSingleton<ITeacherSynchronizationRequester>(sp => sp.GetRequiredService<TeacherSynchronizationRequester>());
        services.AddHostedService(sp => sp.GetRequiredService<TeacherSynchronizationRequester>());
        services.AddHostedService<StudentSynchronizationRequester>();
        if (enableJobs) services.AddHostedService<ClassAutoStartJob>();
        services.AddHostedService<LmsOutboxDispatcher<ClassroomDbContext, LmsActivityIntegrationEvent>>();
        return services;
    }
}
