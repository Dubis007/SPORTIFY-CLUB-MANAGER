using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sportify.Application.Interfaces;
using Sportify.Infrastructure.Authentication;
using Sportify.Infrastructure.Persistence;
using Sportify.Infrastructure.Reports;
using Sportify.Infrastructure.Repositories;
using Sportify.Infrastructure.Storage;

namespace Sportify.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContextPool<SportifyDbContext>(options =>
            options.UseMySQL(configuration.GetConnectionString("DefaultConnection")!)
                   .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)));

        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IEvaluationRepository, EvaluationRepository>();
        services.AddScoped<ITrainingRepository, TrainingRepository>();
        services.AddScoped<ICompetitionRepository, CompetitionRepository>();
        services.AddScoped<IRegistrationRepository, RegistrationRepository>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<IMembershipPlanRepository, MembershipPlanRepository>();
        services.AddScoped<IMemberProfileRepository, MemberProfileRepository>();

        // Services
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IFileStorageService, FileStorageService>();
        services.AddScoped<IMembershipService, Sportify.Infrastructure.Services.MembershipService>();

        // Agentes inteligentes
        // 1) Reactivo: vigilante de membresías (automático, en segundo plano)
        services.AddScoped<Agents.MembershipWatcher>();
        services.AddHostedService<Agents.MembershipWatcherAgent>();
        // 2) Deliberativo: asesor de retención (ReAct con Claude, semiautomático)
        services.AddScoped<Agents.RetentionTools>();
        services.AddScoped<Agents.RulePlanner>();
        services.AddScoped<Agents.RetentionAdvisorAgent>();
        // Datos ficticios para demostrar los agentes (botón de admin)
        services.AddScoped<Agents.DemoDataSeeder>();

        return services;
    }
}

