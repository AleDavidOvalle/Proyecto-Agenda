import { changeLabel, statusLabel } from './appointment-status';

describe('statusLabel', () => {
  it('muestra los estados en español', () => {
    expect(statusLabel('Confirmed')).toBe('Confirmada');
    expect(statusLabel('NoShow')).toBe('No asistió');
  });
});

describe('changeLabel', () => {
  it('un cambio sin usuario del panel lo hizo el cliente', () => {
    expect(changeLabel({ status: 'Confirmed', staffUserName: null })).toBe(
      'Reservada por el cliente',
    );
    expect(changeLabel({ status: 'Cancelled', staffUserName: null })).toBe(
      'Cancelada por el cliente',
    );
  });

  it('un cambio desde el panel dice quién lo hizo', () => {
    expect(changeLabel({ status: 'Attended', staffUserName: 'Marta Ruiz' })).toBe(
      'Marcada como atendida por Marta Ruiz',
    );
    expect(changeLabel({ status: 'NoShow', staffUserName: 'Marta Ruiz' })).toBe(
      'Marcada como "no asistió" por Marta Ruiz',
    );
  });
});
