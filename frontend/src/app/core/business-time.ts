// Las horas de la API vienen con el desfase del negocio ("...T09:00:00-05:00"). Se muestran con ese desfase y no
// con la zona del navegador: si alguien reserva desde otro país, ve la hora de la barbería.

/** El desfase de una hora de la API ("-05:00"), para pasarlo como zona horaria al DatePipe. */
export function offsetOf(start: string): string {
  return /([+-]\d{2}:\d{2}|Z)$/.exec(start)?.[1] ?? 'Z';
}

/** Un día del calendario como lo pide la API: "2026-12-10". Usa los campos locales, no toISOString (que es UTC). */
export function toIsoDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/** Lo contrario de toIsoDate. `new Date("2026-12-10")` no sirve: lo toma como medianoche UTC y en Bogotá es el día 9. */
export function fromIsoDate(isoDate: string): Date {
  const [year, month, day] = isoDate.split('-').map(Number);
  return new Date(year, month - 1, day);
}

/** El día que está `days` días antes o después de "2026-12-10". */
export function addDays(isoDate: string, days: number): string {
  const date = fromIsoDate(isoDate);
  date.setDate(date.getDate() + days);
  return toIsoDate(date);
}
