using System.Text.RegularExpressions;

namespace Agenda.Application.Common;

/// <summary>Los links que van en los correos y llevan a la página pública (el frontend).</summary>
public sealed partial class PublicLinks(string baseUrl)
{
    private readonly string _baseUrl = baseUrl.TrimEnd('/');

    /// <summary>La página para reservar.</summary>
    public string Booking => $"{_baseUrl}/";

    public string Cancel(Guid appointmentId, string code) =>
        $"{_baseUrl}/cancelar?cita={appointmentId}&codigo={Uri.EscapeDataString(code)}";

    public string ResetPassword(string code) => $"{_baseUrl}/panel/restablecer?codigo={Uri.EscapeDataString(code)}";

    /// <summary>
    /// El texto de un correo sin los códigos de sus links, para guardarlo después de enviado: con el código, quien lea la
    /// base podría usar el link (D-29).
    /// </summary>
    public static string HideCodes(string text) => CodeParameter().Replace(text, "$1(oculto)");

    [GeneratedRegex(@"([?&]codigo=)[^\s&]+")]
    private static partial Regex CodeParameter();
}
