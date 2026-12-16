using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Agenda.Domain.Common;

/// <summary>
/// El código secreto de un link que se envía por correo: para cancelar una cita (D-15) o recuperar la contraseña
/// (D-29). Es aleatorio y solo va en el correo; en la base se guarda su hash, así que quien lea la base no puede armar
/// links válidos.
/// </summary>
public static class LinkCode
{
    // 32 bytes = 256 bits: imposible de adivinar probando. Por eso basta SHA-256, sin un hash lento como PBKDF2.
    private const int RandomBytes = 32;

    /// <summary>Un código nuevo, apto para ir en una URL (Base64Url: sin "+", "/" ni "=").</summary>
    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));

    public static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    /// <summary>
    /// Compara en tiempo constante: una comparación normal se detiene en el primer carácter distinto, y midiendo
    /// cuánto tarda se podría ir adivinando el hash de a poco.
    /// </summary>
    public static bool Matches(string code, string hash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Hash(code)), Encoding.UTF8.GetBytes(hash));
}
