import { HttpErrorResponse } from '@angular/common/http';
import { errorMessage } from './problem-details';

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
