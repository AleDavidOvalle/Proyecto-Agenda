using System.Globalization;
using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Appointments;

namespace Agenda.Application.Emails;

/// <summary>Los textos de los correos al cliente, con la fecha y la hora del negocio y en español.</summary>
public sealed class AppointmentEmails(BusinessCalendar calendar, PublicLinks links, BusinessProfile business)
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CO");

    public EmailMessage Confirmation(Appointment appointment, string serviceName, string employeeName, string cancellationCode)
    {
        var when = Describe(appointment.StartUtc);
        return new EmailMessage(
            appointment.Customer.Email,
            $"Tu cita quedó reservada: {serviceName}, {when}",
            $"""
            Hola, {appointment.Customer.Name}:

            Tu cita quedó reservada.

            Servicio: {serviceName}
            Te atiende: {employeeName}
            Cuándo: {when}

            Si no puedes ir, cancélala hasta 2 horas antes con este link:
            {links.Cancel(appointment.Id, cancellationCode)}

            {business.Name}
            """);
    }

    public EmailMessage Reminder(Appointment appointment, string serviceName, string employeeName, string cancellationCode)
    {
        var when = Describe(appointment.StartUtc);
        return new EmailMessage(
            appointment.Customer.Email,
            $"Recordatorio: tu cita es mañana, {when}",
            $"""
            Hola, {appointment.Customer.Name}:

            Te recordamos tu cita de mañana.

            Servicio: {serviceName}
            Te atiende: {employeeName}
            Cuándo: {when}

            Si no puedes ir, cancélala hasta 2 horas antes con este link:
            {links.Cancel(appointment.Id, cancellationCode)}

            {business.Name}
            """);
    }

    public EmailMessage Cancellation(Appointment appointment, string serviceName)
    {
        var when = Describe(appointment.StartUtc);
        return new EmailMessage(
            appointment.Customer.Email,
            $"Cancelaste tu cita: {serviceName}, {when}",
            $"""
            Hola, {appointment.Customer.Name}:

            Tu cita de {serviceName} del {when} quedó cancelada.

            Si quieres, puedes reservar otra cuando quieras.

            {business.Name}
            """);
    }

    /// <summary>El negocio canceló la cita (D-20): sin este correo, el cliente llegaría a una cita que ya no existe.</summary>
    public EmailMessage CancellationByBusiness(Appointment appointment, string serviceName)
    {
        var when = Describe(appointment.StartUtc);
        return new EmailMessage(
            appointment.Customer.Email,
            $"Tu cita fue cancelada: {serviceName}, {when}",
            $"""
            Hola, {appointment.Customer.Name}:

            Lo sentimos: tuvimos que cancelar tu cita del {when} ({serviceName}).

            Puedes reservar otra cuando quieras aquí:
            {links.Booking}

            {business.Name}
            """);
    }

    // Ej.: "jueves 10 de diciembre a las 9:00 a. m.". El "a. m." se arma a mano: el formato "tt" de la cultura depende
    // de la versión de ICU del sistema (en Windows usa espacios especiales), y el texto debe salir igual en Docker.
    private string Describe(DateTime utc)
    {
        var local = calendar.ToLocal(utc);
        var period = local.Hour < 12 ? "a. m." : "p. m.";
        return $"{local.ToString("dddd d 'de' MMMM", Spanish)} a las {local.ToString("h:mm", CultureInfo.InvariantCulture)} {period}";
    }
}
