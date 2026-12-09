import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  {
    path: '',
    title: 'Reserva tu cita',
    loadComponent: () => import('./booking/booking-page').then((m) => m.BookingPage),
  },
  {
    path: 'cancelar',
    title: 'Cancelar mi cita',
    loadComponent: () => import('./cancel/cancel-page').then((m) => m.CancelPage),
  },
  {
    path: 'panel/login',
    title: 'Panel · Iniciar sesión',
    loadComponent: () => import('./panel/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'panel',
    title: 'Panel · Agenda',
    canActivate: [authGuard],
    loadComponent: () => import('./panel/agenda-page').then((m) => m.AgendaPage),
  },
  { path: '**', redirectTo: '' },
];
