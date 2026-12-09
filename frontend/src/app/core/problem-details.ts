import { HttpErrorResponse } from '@angular/common/http';
import { AppointmentInTheWay, ProblemDetails } from './api-models';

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

/** Las citas que impiden el cambio, si la API respondió 409 con la lista (D-21); si no, una lista vacía. */
export function appointmentsInTheWay(error: unknown): AppointmentInTheWay[] {
  if (!(error instanceof HttpErrorResponse) || error.status !== 409) return [];
  const appointments = (error.error as { appointments?: unknown } | null)?.appointments;
  return Array.isArray(appointments) ? (appointments as AppointmentInTheWay[]) : [];
}
