using Agenda.Application.Auth;
using Agenda.Application.Availability;
using Agenda.Application.Booking;
using Agenda.Application.Cancellation;
using Agenda.Application.Emails;
using Agenda.Application.Catalog;
using Agenda.Application.Common;
using Agenda.Application.Configuration;
using Agenda.Application.Panel;
using Agenda.Application.Reminders;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.Application;

public static class DependencyInjection
{
    /// <param name="publicUrl">La dirección de la página pública, para los links de los correos.</param>
    /// <param name="business">El nombre del negocio y demás datos que se muestran al público.</param>
    public static IServiceCollection AddApplication(
        this IServiceCollection services, string businessTimeZoneId, string publicUrl, BusinessProfile business)
    {
        services.AddSingleton(business);
        services.AddSingleton(new PublicLinks(publicUrl));
        services.AddSingleton<AppointmentEmails>();
        services.AddSingleton<StaffEmails>();
        services.AddSingleton(new BusinessCalendar(TimeZoneInfo.FindSystemTimeZoneById(businessTimeZoneId)));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<CatalogQueries>();
        services.AddScoped<AvailabilityQueries>();
        services.AddScoped<BookingService>();
        services.AddSingleton<PasswordAttempts>();
        services.AddScoped<AuthService>();
        services.AddScoped<PasswordRecoveryService>();
        services.AddScoped<PanelQueries>();
        services.AddScoped<PanelAppointmentActions>();
        services.AddScoped<ServiceAdministration>();
        services.AddScoped<StaffUserAdministration>();
        services.AddScoped<EmployeeAdministration>();
        services.AddScoped<EmployeeScheduleAdministration>();
        services.AddScoped<PendingAppointments>();
        services.AddScoped<CustomerCancellationService>();
        services.AddScoped<ReminderService>();
        return services;
    }
}
