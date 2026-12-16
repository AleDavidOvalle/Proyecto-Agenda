using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.Application.Configuration;

/// <param name="Role">"Owner" o "Staff" (D-25).</param>
/// <param name="IsYou">Si es el usuario que hace la consulta: el panel no le ofrece desactivarse ni cambiarse el rol.</param>
/// <param name="Version">La versión de la fila (D-27): el panel la devuelve al editar.</param>
public sealed record AdminUserDto(
    Guid Id, string Name, string Email, string Role, bool IsActive, bool IsYou, string Version);

public sealed record CreateUserCommand(string Name, string Email, string Role, string Password);

/// <param name="Version">La versión que se leyó (D-27).</param>
public sealed record UpdateUserCommand(string Name, string Email, string Role, string? Version);

public sealed record SetPasswordCommand(string Password);

/// <summary>
/// El dueño administra los usuarios del panel (D-26): los crea con una contraseña inicial, les cambia los datos, el rol
/// o la contraseña, y los desactiva. Nada se borra (regla 6). Nadie puede desactivarse ni cambiarse el rol a sí mismo:
/// como solo un dueño activo llega aquí, eso basta para que el negocio nunca se quede sin dueño.
/// </summary>
public sealed class StaffUserAdministration(
    IStaffUserRepository users, IPasswordHasher hasher, IEntityVersions versions)
{
    public async Task<IReadOnlyList<AdminUserDto>> GetAllAsync(Guid actingUserId, CancellationToken cancellationToken) =>
        (await users.GetAllAsync(cancellationToken)).Select(u => ToDto(u, actingUserId)).ToList();

    public async Task<AdminUserDto> CreateAsync(
        CreateUserCommand command, Guid actingUserId, CancellationToken cancellationToken)
    {
        var role = ParseRole(command.Role);
        StaffUser.EnsureValidPassword(command.Password);
        var user = StaffUser.Create(command.Email, command.Name, hasher.Hash(command.Password), role);
        await EnsureEmailIsFreeAsync(user.Email, user.Id, cancellationToken);

        users.Add(user);
        await users.SaveChangesAsync(cancellationToken);
        return ToDto(user, actingUserId);
    }

    public async Task<AdminUserDto> UpdateAsync(
        Guid id, UpdateUserCommand command, Guid actingUserId, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        versions.Expect(user, command.Version);
        var role = ParseRole(command.Role);
        if (id == actingUserId && role != user.Role)
            throw new DomainException("No puedes cambiar tu propio rol. Pídeselo a otro dueño.");

        user.Update(command.Email, command.Name, role);
        await EnsureEmailIsFreeAsync(user.Email, user.Id, cancellationToken);
        await users.SaveChangesAsync(cancellationToken);
        return ToDto(user, actingUserId);
    }

    public async Task<AdminUserDto> SetActiveAsync(
        Guid id, bool active, Guid actingUserId, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        if (id == actingUserId && !active)
            throw new DomainException("No puedes desactivar tu propio usuario.");

        if (active)
            user.Activate();
        else
            user.Deactivate();
        await users.SaveChangesAsync(cancellationToken);
        return ToDto(user, actingUserId);
    }

    /// <summary>
    /// El dueño le pone una contraseña nueva a otro usuario, por ejemplo si la olvidó. La suya la cambia con
    /// <see cref="Auth.AuthService.ChangePasswordAsync"/>, que pide la actual (D-28).
    /// </summary>
    public async Task SetPasswordAsync(
        Guid id, SetPasswordCommand command, Guid actingUserId, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        if (id == actingUserId)
            throw new DomainException("Para cambiar tu propia contraseña tienes que escribir la actual.");

        StaffUser.EnsureValidPassword(command.Password);
        user.ChangePasswordHash(hasher.Hash(command.Password));
        await users.SaveChangesAsync(cancellationToken);
    }

    // Se revisa antes de guardar para dar el mensaje claro; si dos se guardan a la vez, el índice único decide.
    private async Task EnsureEmailIsFreeAsync(string email, Guid userId, CancellationToken cancellationToken)
    {
        var owner = await users.GetByEmailAsync(email, cancellationToken);
        if (owner is not null && owner.Id != userId)
            throw new EmailInUseException();
    }

    // Solo los nombres ("Owner", "Staff"): Enum.TryParse también aceptaría números como "1".
    private static StaffRole ParseRole(string role) =>
        Enum.GetNames<StaffRole>().Contains(role)
            ? Enum.Parse<StaffRole>(role)
            : throw new DomainException("El rol no es válido.");

    private async Task<StaffUser> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await users.GetAsync(id, cancellationToken) ?? throw new NotFoundException("El usuario no existe.");

    private AdminUserDto ToDto(StaffUser u, Guid actingUserId) =>
        new(u.Id, u.Name, u.Email, u.Role.ToString(), u.IsActive, u.Id == actingUserId, versions.Of(u));
}
