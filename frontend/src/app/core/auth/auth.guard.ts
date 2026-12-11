import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSession } from './auth-session';

/**
 * Protege las páginas del panel. Es solo para no mostrar una pantalla vacía: quien protege los datos es la API, que
 * responde 401 sin un token válido.
 */
export const authGuard: CanActivateFn = () =>
  inject(AuthSession).isAuthenticated() || inject(Router).createUrlTree(['/panel/login']);

/**
 * La configuración del negocio es solo del dueño (D-25): el personal que llega a esas rutas (por un link o escribiendo
 * la dirección) vuelve a la agenda. También aquí quien protege los datos es la API, con un 403.
 */
export const ownerGuard: CanActivateFn = () =>
  inject(AuthSession).isOwner() || inject(Router).createUrlTree(['/panel']);
