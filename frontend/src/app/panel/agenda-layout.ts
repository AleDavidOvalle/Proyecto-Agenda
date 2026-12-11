import { PanelAppointment, TimeRange } from '../core/api-models';
import { addDays } from '../core/business-time';

// Cálculos de la vista de día y de semana: dónde va cada bloque y de qué alto. Son funciones puras (sin Angular), así que se
// prueban solas. Todo se mide en minutos desde la medianoche, en la hora del negocio.

/** Alto en píxeles de un minuto: 15 minutos = 24 px, una hora = 96 px. */
export const PixelsPerMinute = 1.6;

const DefaultRange = { start: 8 * 60, end: 18 * 60 };

/** "09:30:00" → 570. */
export function minutesOfTime(time: string): number {
  const [hours, minutes] = time.split(':').map(Number);
  return hours * 60 + minutes;
}

/**
 * "2026-12-10T09:30:00-05:00" → 570. Se leen la hora y los minutos tal como vienen, que ya están en la hora del
 * negocio; convertir a Date los pasaría a la zona del navegador.
 */
export function minutesOfDateTime(dateTime: string): number {
  return minutesOfTime(dateTime.slice(11, 16));
}

/**
 * Las horas que muestra la agenda: de la primera hora de trabajo o de cita a la última, redondeadas a horas enteras.
 * Recibe los horarios de todas las columnas: los empleados del día, o los siete días de un empleado. Si no hay nada,
 * de 8:00 a 18:00.
 */
export function visibleRange(workingIntervals: TimeRange[], appointments: PanelAppointment[]) {
  const starts = [
    ...workingIntervals.map((i) => minutesOfTime(i.start)),
    ...appointments.map((a) => minutesOfDateTime(a.start)),
  ];
  const ends = [
    ...workingIntervals.map((i) => minutesOfTime(i.end)),
    ...appointments.map((a) => minutesOfDateTime(a.end) || 24 * 60), // Una cita que termina a medianoche.
  ];
  if (starts.length === 0) return DefaultRange;

  return {
    start: Math.floor(Math.min(...starts) / 60) * 60,
    end: Math.ceil(Math.max(...ends) / 60) * 60,
  };
}

/** "2026-12-10T09:30:00-05:00" → "2026-12-10": el día de la cita en la hora del negocio, tal como viene. */
export function dateOfDateTime(dateTime: string): string {
  return dateTime.slice(0, 10);
}

/** Los siete días de la semana que empieza ese lunes: ["2026-12-07", …, "2026-12-13"]. */
export function weekDates(monday: string): string[] {
  return Array.from({ length: 7 }, (_, i) => addDays(monday, i));
}

/** La posición vertical de un rango dentro de la agenda, en píxeles. */
export function placement(startMinutes: number, endMinutes: number, rangeStart: number) {
  return {
    top: (startMinutes - rangeStart) * PixelsPerMinute,
    height: (endMinutes - startMinutes) * PixelsPerMinute,
  };
}

/** Las horas en punto que se marcan a la izquierda: [480, 540, …]. */
export function hourMarks(range: { start: number; end: number }): number[] {
  const marks: number[] = [];
  for (let minutes = range.start; minutes <= range.end; minutes += 60) marks.push(minutes);
  return marks;
}

/** "-05:00" → -300. */
export function offsetMinutes(dateTime: string): number {
  const match = /([+-])(\d{2}):(\d{2})$/.exec(dateTime);
  if (!match) return 0;
  const minutes = Number(match[2]) * 60 + Number(match[3]);
  return match[1] === '-' ? -minutes : minutes;
}

/** La fecha y los minutos actuales en la zona del negocio, a partir del reloj del navegador y el desfase del negocio. */
export function businessNow(nowMs: number, offset: number): { date: string; minutes: number } {
  const local = new Date(nowMs + offset * 60_000); // Se leen los campos UTC de esta fecha corrida.
  return {
    date: local.toISOString().slice(0, 10),
    minutes: local.getUTCHours() * 60 + local.getUTCMinutes(),
  };
}

/** 540 → "9 a. m.", para las marcas de la izquierda. */
export function hourLabel(minutes: number): string {
  const hour = Math.floor(minutes / 60) % 24;
  const display = hour % 12 === 0 ? 12 : hour % 12;
  return `${display} ${hour < 12 ? 'a. m.' : 'p. m.'}`;
}

/** "09:00:00" → "9:00". */
export function shortTime(time: string): string {
  const [hours, minutes] = time.split(':');
  return `${Number(hours)}:${minutes}`;
}

/** "Laura Gómez" → "LG". */
export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('');
}
