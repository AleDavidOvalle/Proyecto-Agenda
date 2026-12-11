namespace Agenda.Domain.Staff;

/// <summary>Lo que puede hacer un usuario del panel (D-25).</summary>
public enum StaffRole
{
    /// <summary>El dueño: todo el panel, incluida la configuración del negocio (servicios, empleados, horarios).</summary>
    Owner,

    /// <summary>El personal: la agenda del día y de la semana, y los cambios de estado de las citas.</summary>
    Staff,
}
