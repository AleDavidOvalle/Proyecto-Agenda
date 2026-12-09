import { PanelAppointment, PanelEmployee } from '../core/api-models';
import {
  businessNow,
  hourMarks,
  initials,
  minutesOfDateTime,
  offsetMinutes,
  placement,
  visibleRange,
} from './agenda-layout';

const employee = (intervals: [string, string][]): PanelEmployee => ({
  id: 'e',
  name: 'Laura',
  workingIntervals: intervals.map(([start, end]) => ({ start, end })),
});

const appointment = (start: string, end: string) =>
  ({
    start: `2026-12-10T${start}:00-05:00`,
    end: `2026-12-10T${end}:00-05:00`,
  }) as PanelAppointment;

describe('agenda-layout', () => {
  it('lee la hora tal como viene, en la zona del negocio, sin pasarla a la del navegador', () => {
    expect(minutesOfDateTime('2026-12-10T09:30:00-05:00')).toBe(570);
  });

  it('muestra desde la primera hora en que alguien trabaja hasta la última, en horas enteras', () => {
    const range = visibleRange(
      [
        employee([
          ['09:00:00', '12:00:00'],
          ['13:00:00', '17:30:00'],
        ]),
        employee([['10:00:00', '14:00:00']]),
      ],
      [],
    );

    expect(range).toEqual({ start: 9 * 60, end: 18 * 60 });
  });

  it('también muestra una cita que quedó fuera del horario', () => {
    const range = visibleRange(
      [employee([['09:00:00', '12:00:00']])],
      [appointment('07:30', '08:00')],
    );

    expect(range.start).toBe(7 * 60);
  });

  it('un día sin horarios ni citas muestra de 8:00 a 18:00', () => {
    expect(visibleRange([employee([])], [])).toEqual({ start: 480, end: 1080 });
  });

  it('un bloque mide 1.6 px por minuto desde el inicio de la agenda', () => {
    // Una cita de 9:15 a 9:45 en una agenda que empieza a las 9:00.
    expect(placement(555, 585, 540)).toEqual({ top: 24, height: 48 });
  });

  it('marca cada hora en punto', () => {
    expect(hourMarks({ start: 540, end: 720 })).toEqual([540, 600, 660, 720]);
  });

  it('calcula la hora del negocio con su desfase, aunque el navegador esté en otra zona', () => {
    // 2026-12-10 03:30 UTC son las 22:30 del día 9 en Bogotá.
    const now = Date.UTC(2026, 11, 10, 3, 30);

    expect(businessNow(now, offsetMinutes('2026-12-09T22:30:00-05:00'))).toEqual({
      date: '2026-12-09',
      minutes: 22 * 60 + 30,
    });
  });

  it('saca las iniciales del nombre', () => {
    expect(initials('Laura Gómez')).toBe('LG');
    expect(initials('pedro')).toBe('P');
  });
});
