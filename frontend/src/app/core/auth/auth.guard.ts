import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSession } from './auth-session';

/**
 * Protege las páginas del panel. Es solo para no mostrar una pantalla vacía: quien protege los datos es la API, que
 * responde 401 sin un token válido.
 */
export const authGuard: CanActivateFn = () =>
  inject(AuthSession).isAuthenticated() || inject(Router).createUrlTree(['/panel/login']);
