import { addDays, fromIsoDate, offsetOf, toIsoDate } from './business-time';

describe('business-time', () => {
  it('toma el desfase de la hora que manda la API', () => {
    expect(offsetOf('2026-12-10T09:00:00-05:00')).toBe('-05:00');
    expect(offsetOf('2026-12-10T14:00:00Z')).toBe('Z');
  });

  it('convierte un día del calendario al formato de la API y de vuelta', () => {
    const date = new Date(2026, 11, 10); // Los meses empiezan en 0: diciembre es 11.

    expect(toIsoDate(date)).toBe('2026-12-10');
    expect(fromIsoDate('2026-12-10')).toEqual(date);
  });

  it('no corre el día al leer una fecha de la API', () => {
    // new Date('2026-12-01') sería medianoche UTC, que en Bogotá todavía es el 30 de noviembre.
    expect(fromIsoDate('2026-12-01').getDate()).toBe(1);
  });
});

describe('addDays', () => {
  it('pasa de mes y de año', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2026-12-01', -1)).toBe('2026-11-30');
  });
});
