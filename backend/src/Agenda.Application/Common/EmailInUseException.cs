namespace Agenda.Application.Common;

/// <summary>Otro usuario del panel ya tiene ese correo (D-26). Es un 409: el dato choca con uno que ya existe.</summary>
public sealed class EmailInUseException() : Exception("Ya hay un usuario con ese correo.");
