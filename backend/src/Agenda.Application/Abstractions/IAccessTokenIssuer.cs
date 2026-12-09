using Agenda.Domain.Staff;

namespace Agenda.Application.Abstractions;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Emite el token con el que el panel se identifica en cada petición. Infrastructure lo firma como JWT.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(StaffUser user);
}
