namespace Agenda.Application.Abstractions;

/// <summary>Calcula y verifica hashes de contraseñas. La implementación (el algoritmo) vive en Infrastructure.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}
