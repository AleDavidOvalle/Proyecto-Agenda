namespace Agenda.Application.Common;

/// <summary>Los links que van en los correos y llevan a la página pública (el frontend).</summary>
public sealed class PublicLinks(string baseUrl)
{
    private readonly string _baseUrl = baseUrl.TrimEnd('/');

    /// <summary>La página para reservar.</summary>
    public string Booking => $"{_baseUrl}/";

    public string Cancel(Guid appointmentId, string code) =>
        $"{_baseUrl}/cancelar?cita={appointmentId}&codigo={Uri.EscapeDataString(code)}";
}
