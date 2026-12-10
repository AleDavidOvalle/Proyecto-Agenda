import { EmployeeSchedule, WorkingDay } from '../core/api-models';

// La semana como la edita la pantalla. Las horas van como "HH:mm" (lo que muestran las listas) y se convierten al
// formato de la API ("HH:mm:ss") solo al guardar. Las reglas las revisa la API: aquí solo se arma el formulario.

export interface BreakForm {
  start: string;
  end: string;
}

export interface DayForm {
  /** 0 = domingo … 6 = sábado, como DayOfWeek en .NET. */
  day: number;
  label: string;
  works: boolean;
  start: string;
  end: string;
  breaks: BreakForm[];
}

/** De lunes a domingo, como se lee una semana de trabajo. */
const Week: { day: number; label: string }[] = [
  { day: 1, label: 'Lunes' },
  { day: 2, label: 'Martes' },
  { day: 3, label: 'Miércoles' },
  { day: 4, label: 'Jueves' },
  { day: 5, label: 'Viernes' },
  { day: 6, label: 'Sábado' },
  { day: 0, label: 'Domingo' },
];

/** Las horas que se pueden elegir: cada 15 minutos, de 00:00 a 23:45. */
export const TimeOptions: string[] = Array.from({ length: 96 }, (_, i) => fromMinutes(i * 15));

/** "09:00" → "9:00", como se muestran las horas en la agenda. */
export function timeLabel(time: string): string {
  return time.replace(/^0(\d)/, '$1');
}

/** Los 7 días con lo que trae la API; los que no vienen quedan sin trabajar, con 9:00–18:00 listo por si se activan. */
export function toWeek(schedule: EmployeeSchedule): DayForm[] {
  return Week.map(({ day, label }) => {
    const working = schedule.days.find((d) => d.day === day);
    return {
      day,
      label,
      works: !!working,
      start: working ? short(working.start) : '09:00',
      end: working ? short(working.end) : '18:00',
      breaks: (working?.breaks ?? []).map((b) => ({ start: short(b.start), end: short(b.end) })),
    };
  });
}

/** Lo que se envía en el PUT: solo los días que trabaja, en el formato de la API. */
export function toCommand(week: DayForm[]): { days: WorkingDay[] } {
  return {
    days: week
      .filter((d) => d.works)
      .map((d) => ({
        day: d.day,
        start: long(d.start),
        end: long(d.end),
        breaks: d.breaks.map((b) => ({ start: long(b.start), end: long(b.end) })),
      })),
  };
}

/** Un descanso nuevo: una hora a mitad del día (o lo que quepa), para que casi siempre sea válido sin tocarlo. */
export function defaultBreak(day: DayForm): BreakForm {
  const start = toMinutes(day.start);
  const end = toMinutes(day.end);
  const middle = Math.floor((start + end) / 2 / 15) * 15;
  return { start: fromMinutes(middle), end: fromMinutes(Math.min(middle + 60, end)) };
}

function short(time: string): string {
  return time.slice(0, 5);
}

function long(time: string): string {
  return `${time}:00`;
}

function toMinutes(time: string): number {
  const [hours, minutes] = time.split(':').map(Number);
  return hours * 60 + minutes;
}

function fromMinutes(total: number): string {
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`;
}
