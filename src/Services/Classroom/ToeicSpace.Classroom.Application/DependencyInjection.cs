using System.Reflection;
using ToeicSpace.Classroom.Application.Common.Behaviors;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();
        services.AddScoped<StudentAssignmentAccess>();
        services.AddScoped<AssignmentWorkService>();
        services.AddScoped<AssignmentGradingService>();
        services.AddMediatR(config => config.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped<TeacherEligibilityService>();
        services.AddScoped<StudentEligibilityService>();
        services.AddScoped<ClassActivationService>();
        services.AddScoped<ClassRestorationService>();
        services.AddScoped<ClassAccessService>();
        services.AddScoped<PostAccess>();
        services.AddScoped<MessagingAccess>();
        return services;
    }
}
