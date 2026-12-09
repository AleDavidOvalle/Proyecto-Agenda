namespace Agenda.Application.Common;

/// <summary>
/// El login falló. El mensaje es el mismo si el correo no existe o si la contraseña está mal: así nadie puede
/// usar el login para averiguar qué correos tienen cuenta.
/// </summary>
public sealed class InvalidCredentialsException() : Exception("Correo o contraseña incorrectos.");
