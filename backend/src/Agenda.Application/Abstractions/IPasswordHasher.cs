namespace Agenda.Application.Abstractions;

/// <summary>Calcula y verifica hashes de contraseñas. La implementación (el algoritmo) vive en Infrastructure.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <param name="passwordHash">
    /// Null si el usuario no existe: devuelve false, pero tarda lo mismo que con un hash de verdad. Si respondiera antes,
    /// midiendo el tiempo se podría saber qué correos tienen cuenta (D-30).
    /// </param>
    bool Verify(string? passwordHash, string password);
}
