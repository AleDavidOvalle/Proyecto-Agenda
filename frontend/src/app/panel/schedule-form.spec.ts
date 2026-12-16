import { EmployeeSchedule } from '../core/api-models';
import { defaultBreak, TimeOptions, timeLabel, toCommand, toWeek } from './schedule-form';

const schedule: EmployeeSchedule = {
  employeeId: 'e1',
  employeeName: 'Laura Gómez',
  days: [
    {
      day: 1,
      start: '09:00:00',
      end: '18:00:00',
      breaks: [{ start: '12:00:00', end: '13:00:00' }],
    },
    { day: 6, start: '08:00:00', end: '12:00:00', breaks: [] },
  ],
  daysOff: [],
  version: 'v1',
};

describe('schedule-form', () => {
  it('arma la semana de lunes a domingo con lo que trae la API', () => {
    const week = toWeek(schedule);

    expect(week.map((d) => d.label)).toEqual([
      'Lunes',
      'Martes',
      'Miércoles',
      'Jueves',
      'Viernes',
      'Sábado',
      'Domingo',
    ]);
    expect(week[0]).toEqual({
      day: 1,
      label: 'Lunes',
      works: true,
      start: '09:00',
      end: '18:00',
      breaks: [{ start: '12:00', end: '13:00' }],
    });
    expect(week[1]).toMatchObject({
      day: 2,
      works: false,
      start: '09:00',
      end: '18:00',
      breaks: [],
    });
    expect(week[6].day).toBe(0);
  });

  it('envía solo los días que trabaja, en el formato de la API, y vuelve a lo mismo que llegó', () => {
    const week = toWeek(schedule);
    week[0].works = false;

    expect(toCommand(toWeek(schedule))).toEqual({ days: schedule.days });
    expect(toCommand(week).days.map((d) => d.day)).toEqual([6]);
  });

  it('propone un descanso de una hora a mitad del día, sin salirse del horario', () => {
    const [monday, , , , , saturday] = toWeek(schedule);

    expect(defaultBreak(monday)).toEqual({ start: '13:30', end: '14:30' });
    expect(defaultBreak({ ...saturday, start: '08:00', end: '08:30' })).toEqual({
      start: '08:15',
      end: '08:30',
    });
  });

  it('ofrece las horas cada 15 minutos y las muestra sin el cero de adelante', () => {
    expect(TimeOptions).toHaveLength(96);
    expect(TimeOptions.slice(0, 2)).toEqual(['00:00', '00:15']);
    expect(TimeOptions.at(-1)).toBe('23:45');
    expect(timeLabel('09:30')).toBe('9:30');
    expect(timeLabel('13:00')).toBe('13:00');
  });
});
