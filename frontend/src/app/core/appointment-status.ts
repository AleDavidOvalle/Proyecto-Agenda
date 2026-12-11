/** Los estados de una cita como los manda la API, con su nombre para mostrar. */
const StatusLabels: Record<string, string> = {
  Confirmed: 'Confirmada',
  Attended: 'Atendida',
  NoShow: 'No asistió',
  Cancelled: 'Cancelada',
};

export function statusLabel(status: string): string {
  return StatusLabels[status] ?? status;
}

/** Lo que pasó en cada cambio, como se lee en el historial de la cita (D-24). */
const ChangeLabels: Record<string, string> = {
  Confirmed: 'Reservada',
  Attended: 'Marcada como atendida',
  NoShow: 'Marcada como "no asistió"',
  Cancelled: 'Cancelada',
};

/** "Cancelada por el cliente", "Marcada como atendida por Marta Ruiz". */
export function changeLabel(change: { status: string; staffUserName: string | null }): string {
  const what = ChangeLabels[change.status] ?? statusLabel(change.status);
  return `${what} por ${change.staffUserName ?? 'el cliente'}`;
}
