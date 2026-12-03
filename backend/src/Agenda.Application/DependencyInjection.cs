using Agenda.Application.Availability;
using Agenda.Application.Booking;
using Agenda.Application.Catalog;
using Agenda.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, string businessTimeZoneId)
    {
        services.AddSingleton(new BusinessCalendar(TimeZoneInfo.FindSystemTimeZoneById(businessTimeZoneId)));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<CatalogQueries>();
        services.AddScoped<AvailabilityQueries>();
        services.AddScoped<BookingService>();
        return services;
    }
}
