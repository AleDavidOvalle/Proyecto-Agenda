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

/// <summary>Un "hash" que se puede leer en las pruebas: el formato importa, no la criptografía.</summary>
internal sealed class FakeHasher : IPasswordHasher
{
    public static string HashOf(string password) => $"hash:{password}";

    public string Hash(string password) => HashOf(password);

    public bool Verify(string passwordHash, string password) => passwordHash == HashOf(password);
}
