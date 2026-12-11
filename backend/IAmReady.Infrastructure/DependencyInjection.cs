using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Advertisements;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Commercial;
using IAmReady.Application.Features.Content;
using IAmReady.Application.Features.Practical;
using IAmReady.Infrastructure.Identity;
using IAmReady.Infrastructure.Persistence;
using IAmReady.Infrastructure.Services;
using IAmReady.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IAmReady.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var connectionString = config.GetConnectionString("DefaultConnection")
                                   ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
            });
        });

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<ILocalFileStorageAdapter, LocalFileStorageAdapter>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IPaymentProviderStrategy, SandboxPaymentSimulatorStrategy>();
        services.AddScoped<IPaymentProviderFactory, PaymentProviderFactory>();
        services.AddScoped<ISubscriptionAccessService, SubscriptionAccessService>();
        services.AddScoped<ICommercialService, CommercialService>();
        services.AddScoped<IAdvertisementService, AdvertisementService>();
        services.AddScoped<AcademicService>();
        services.AddScoped<IAcademicService>(sp => sp.GetRequiredService<AcademicService>());
        services.AddScoped<IEnrollmentQueryService>(sp => sp.GetRequiredService<AcademicService>());
        services.AddScoped<ICourseAuthorizationService>(sp => sp.GetRequiredService<AcademicService>());
        services.AddScoped<IProgressCalculationStrategy, ConfigurableWeightedProgressStrategy>();
        services.AddScoped<MaterialAndProgressService>();
        services.AddScoped<IMaterialService>(sp => sp.GetRequiredService<MaterialAndProgressService>());
        services.AddScoped<IProgressService>(sp => sp.GetRequiredService<MaterialAndProgressService>());
        services.AddScoped<AssessmentAndNotificationService>();
        services.AddScoped<IAssessmentService>(sp => sp.GetRequiredService<AssessmentAndNotificationService>());
        services.AddScoped<INotificationService>(sp => sp.GetRequiredService<AssessmentAndNotificationService>());
        services.AddScoped<IPracticalAndReportingService, PracticalAndReportingService>();

        return services;
    }
}
