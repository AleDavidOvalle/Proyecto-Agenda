using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Auth;
using Agenda.Infrastructure.Email;
using Agenda.Infrastructure.Jobs;
using Agenda.Infrastructure.Persistence;
using Agenda.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions,
        EmailOptions emailOptions,
        JobsOptions jobsOptions)
    {
        jwtOptions.Validate();

        services.AddDbContext<AgendaDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IServiceRepository, ServiceRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IStaffUserRepository, StaffUserRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IEntityVersions, EntityVersions>();

        services.AddSingleton(jwtOptions);
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.AddSingleton(emailOptions);
        services.AddScoped<IEmailOutbox, EmailOutbox>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<OutboxProcessor>();

        services.AddSingleton(jobsOptions);
        if (jobsOptions.Enabled)
        {
            services.AddHostedService<OutboxWorker>();
            services.AddHostedService<ReminderWorker>();
        }
        return services;
    }
}
