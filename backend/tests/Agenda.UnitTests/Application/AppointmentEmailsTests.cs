using Agenda.Application.Common;
using Agenda.Application.Emails;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;

namespace Agenda.UnitTests.Application;

public class AppointmentEmailsTests
{
    private static readonly AppointmentEmails Emails = new(
        new BusinessCalendar(TimeZoneInfo.FindSystemTimeZoneById("America/Bogota")),
        new PublicLinks("http://localhost:4200/"),
        new BusinessProfile("Barbería La Navaja"));

    private static Appointment BookAt(DateTime startUtc)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        return Appointment.Book(employee, service, startUtc, new Customer("Ana", "ana@correo.com", "300"), startUtc.AddDays(-1));
    }

    [Fact]
    public void Confirmation_UsesTheBusinessTimeInSpanish_AndTheCancelLink()
    {
        // 14:00 UTC son las 9:00 en Bogotá (UTC-5).
        var appointment = BookAt(new DateTime(2026, 12, 10, 14, 0, 0, DateTimeKind.Utc));

        var email = Emails.Confirmation(appointment, "Corte", "Laura", "codigo-123");

        Assert.Equal("ana@correo.com", email.To);
        Assert.Equal("Tu cita quedó reservada: Corte, jueves 10 de diciembre a las 9:00 a. m.", email.Subject);
        Assert.Contains($"http://localhost:4200/cancelar?cita={appointment.Id}&codigo=codigo-123", email.Body);
        Assert.EndsWith("Barbería La Navaja", email.Body);
    }

    [Fact]
    public void CancellationByBusiness_ApologizesAndLinksToBookAgain()
    {
        var appointment = BookAt(new DateTime(2026, 12, 10, 19, 30, 0, DateTimeKind.Utc));

        var email = Emails.CancellationByBusiness(appointment, "Corte");

        Assert.Equal("Tu cita fue cancelada: Corte, jueves 10 de diciembre a las 2:30 p. m.", email.Subject);
        Assert.Contains("tuvimos que cancelar tu cita del jueves 10 de diciembre a las 2:30 p. m. (Corte).", email.Body);
        Assert.DoesNotContain("m..", email.Body); // La hora ya termina en punto: la frase no puede agregar otro.
        Assert.Contains("http://localhost:4200/", email.Body);
        Assert.DoesNotContain("/cancelar", email.Body);
    }
}
