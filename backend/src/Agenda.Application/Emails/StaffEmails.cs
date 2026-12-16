using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Staff;

namespace Agenda.Application.Emails;

/// <summary>Los textos de los correos a quienes usan el panel.</summary>
public sealed class StaffEmails(PublicLinks links, BusinessProfile business)
{
    public EmailMessage PasswordRecovery(StaffUser user, string code) => new(
        user.Email,
        "Recupera tu contraseña",
        $"""
        Hola, {user.Name}:

        Alguien pidió recuperar la contraseña de tu usuario en el panel. Si fuiste tú, elige una nueva con este link:
        {links.ResetPassword(code)}

        El link vence en {PasswordReset.Lifetime.TotalMinutes:0} minutos y sirve una sola vez.

        Si no fuiste tú, no tienes que hacer nada: tu contraseña sigue igual.

        {business.Name}
        """);
}
