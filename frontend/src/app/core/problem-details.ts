import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './api-models';

const GenericMessage = 'Algo salió mal. Intenta de nuevo en un momento.';

/**
 * El mensaje para mostrarle al usuario. Los errores de negocio (400, 404, 409) traen su mensaje en español en
 * `title` (D-08); para los demás (500, sin conexión) se muestra uno genérico y no el detalle técnico.
 */
export function errorMessage(error: unknown): string {
  if (!(error instanceof HttpErrorResponse) || error.status >= 500 || error.status === 0) {
    return GenericMessage;
  }
  const problem = error.error as ProblemDetails | null;
  return problem?.title ?? GenericMessage;
}
