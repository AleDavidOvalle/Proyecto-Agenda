using Agenda.Application.Abstractions;
using Agenda.Domain.Staff;

namespace Agenda.UnitTests.Application;

/// <summary>Los usuarios del panel en memoria, para probar Application sin base de datos.</summary>
internal sealed class FakeStaffUsers : IStaffUserRepository
{
    public List<StaffUser> Items { get; } = [];

    public int Saves { get; private set; }

    public Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Email == normalizedEmail));

    public Task<IReadOnlyList<StaffUser>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StaffUser>>(Items.Where(u => ids.Contains(u.Id)).ToList());

    public Task<StaffUser?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Id == id));

    public Task<IReadOnlyList<StaffUser>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StaffUser>>(Items.OrderBy(u => u.Name).ToList());

    public void Add(StaffUser user) => Items.Add(user);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

/// <summary>
/// Versiones en memoria (D-27): todas valen "v1". La comparación de verdad la hace SQL Server y se prueba en las
/// pruebas de integración; aquí solo se anota qué versión se esperó.
/// </summary>
internal sealed class FakeVersions : Agenda.Application.Abstractions.IEntityVersions
{
    public List<string?> Expected { get; } = [];

    public string Of(Agenda.Domain.Common.Entity entity) => "v1";

    public void Expect(Agenda.Domain.Common.Entity entity, string? version) => Expected.Add(version);
}

/// <summary>Un "hash" que se puede leer en las pruebas: el formato importa, no la criptografía.</summary>
internal sealed class FakeHasher : IPasswordHasher
{
    public static string HashOf(string password) => $"hash:{password}";

    /// <summary>Cuántas contraseñas se revisaron, también las de correos sin usuario.</summary>
    public int Verifications { get; private set; }

    public string Hash(string password) => HashOf(password);

    public bool Verify(string? passwordHash, string password)
    {
        Verifications++;
        return passwordHash == HashOf(password);
    }
}

/// <summary>Un reloj que se mueve a mano.</summary>
internal sealed class FakeClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 16, 15, 0, 0, TimeSpan.Zero);

    public void Advance(TimeSpan time) => _now += time;

    public override DateTimeOffset GetUtcNow() => _now;
}
