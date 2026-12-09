import { durationLabel } from './durations';

describe('durationLabel', () => {
  it('escribe la duración en minutos y horas', () => {
    expect(durationLabel(15)).toBe('15 min');
    expect(durationLabel(60)).toBe('1 h');
    expect(durationLabel(90)).toBe('1 h 30 min');
  });
});
