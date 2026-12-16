import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthSession } from './auth-session';

/** Todo lo del panel está bajo esta ruta en la API, y solo ahí hace falta el token. */
const PanelApi = '/api/panel/';

/**
 * Agrega el token a las peticiones del panel. Las de la página pública no lo llevan aunque haya sesión: el token
 * solo viaja adonde se necesita.
 *
 * Si la API responde 401 (el token venció o ya no es válido), se cierra la sesión y se vuelve al login. Salvo que el
 * token ya sea otro: una petición que iba en camino al cambiar la contraseña (D-28) no cierra la sesión nueva.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith(PanelApi)) return next(request);

  const session = inject(AuthSession);
  const router = inject(Router);
  const token = session.token();
  const authorized = token
    ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : request;

  return next(authorized).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && session.token() === token) {
        session.logout();
        void router.navigate(['/panel/login'], { queryParams: { sesion: 'vencida' } });
      }
      return throwError(() => error);
    }),
  );
};
