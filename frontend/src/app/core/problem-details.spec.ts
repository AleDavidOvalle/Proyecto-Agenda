import { HttpErrorResponse } from '@angular/common/http';
import { appointmentsInTheWay, errorMessage } from './problem-details';

describe('errorMessage', () => {
  it('muestra el mensaje en español que manda la API en los errores de negocio', () => {
    const error = new HttpErrorResponse({
      status: 409,
      error: { status: 409, title: 'Ese turno ya no está disponible.' },
    });

    expect(errorMessage(error)).toBe('Ese turno ya no está disponible.');
  });

  it('no muestra detalles técnicos de un error 500 ni de una falla de conexión', () => {
    expect(
      errorMessage(
        new HttpErrorResponse({ status: 500, error: { title: 'NullReferenceException' } }),
      ),
    ).toBe('Algo salió mal. Intenta de nuevo en un momento.');
    expect(errorMessage(new HttpErrorResponse({ status: 0 }))).toBe(
      'Algo salió mal. Intenta de nuevo en un momento.',
    );
  });
});

describe('appointmentsInTheWay', () => {
  it('lee las citas que manda la API con un 409, y nada en otros errores', () => {
    const appointment = {
      id: 'a1',
      start: '2026-12-11T15:00:00-05:00',
      end: '2026-12-11T15:30:00-05:00',
      serviceName: 'Corte',
      customerName: 'Ana',
    };

    expect(
      appointmentsInTheWay(
        new HttpErrorResponse({ status: 409, error: { title: 'x', appointments: [appointment] } }),
      ),
    ).toEqual([appointment]);
    expect(
      appointmentsInTheWay(
        new HttpErrorResponse({
          status: 409,
          error: { title: 'Ese turno ya no está disponible.' },
        }),
      ),
    ).toEqual([]);
    expect(
      appointmentsInTheWay(
        new HttpErrorResponse({ status: 400, error: { appointments: [appointment] } }),
      ),
    ).toEqual([]);
  });
});
