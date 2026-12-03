using Microsoft.Extensions.DependencyInjection;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;

namespace Sportify.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IColombiaClock, SystemColombiaClock>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IMedicalRecordService, MedicalRecordService>();
        services.AddScoped<IAttendanceBillingService, AttendanceBillingService>();
        services.AddScoped<IVirtualCarnetService, VirtualCarnetService>();
        services.AddScoped<IAlertsService, AlertsService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IMemberCreditService, MemberCreditService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IEvaluationService, EvaluationService>();
        services.AddScoped<ITrainingService, TrainingService>();
        services.AddScoped<ICompetitionService, CompetitionService>();
        services.AddScoped<IRegistrationService, RegistrationService>();
        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<IMembershipPlanService, MembershipPlanService>();
        services.AddScoped<IMemberProfileService, MemberProfileService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ISuperAdminService, SuperAdminService>();

        return services;
    }
}
