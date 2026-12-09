import { statusLabel } from './appointment-status';

describe('statusLabel', () => {
  it('muestra los estados en español', () => {
    expect(statusLabel('Confirmed')).toBe('Confirmada');
    expect(statusLabel('NoShow')).toBe('No asistió');
  });
});
