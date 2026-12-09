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
