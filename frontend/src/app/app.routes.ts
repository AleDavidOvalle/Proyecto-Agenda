import { Routes } from '@angular/router';
import { authGuard, ownerGuard } from './core/auth/auth.guard';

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
    path: 'panel/recuperar',
    title: 'Panel · Recuperar contraseña',
    loadComponent: () => import('./panel/recover-password-page').then((m) => m.RecoverPasswordPage),
  },
  {
    // El link del correo (D-29).
    path: 'panel/restablecer',
    title: 'Panel · Contraseña nueva',
    loadComponent: () => import('./panel/reset-password-page').then((m) => m.ResetPasswordPage),
  },
  {
    // Todo el panel comparte el menú de arriba (D-21) y exige la sesión.
    path: 'panel',
    canActivate: [authGuard],
    loadComponent: () => import('./panel/panel-shell').then((m) => m.PanelShell),
    children: [
      {
        path: '',
        title: 'Panel · Agenda',
        loadComponent: () => import('./panel/agenda-page').then((m) => m.AgendaPage),
      },
      {
        path: 'semana',
        title: 'Panel · Semana',
        loadComponent: () => import('./panel/week-page').then((m) => m.WeekPage),
      },
      {
        path: 'servicios',
        title: 'Panel · Servicios',
        canActivate: [ownerGuard],
        loadComponent: () => import('./panel/services-page').then((m) => m.ServicesPage),
      },
      {
        path: 'empleados',
        title: 'Panel · Empleados',
        canActivate: [ownerGuard],
        loadComponent: () => import('./panel/employees-page').then((m) => m.EmployeesPage),
      },
      {
        path: 'usuarios',
        title: 'Panel · Usuarios',
        canActivate: [ownerGuard],
        loadComponent: () => import('./panel/users-page').then((m) => m.UsersPage),
      },
      {
        path: 'empleados/:id/horario',
        title: 'Panel · Horario',
        canActivate: [ownerGuard],
        loadComponent: () => import('./panel/schedule-page').then((m) => m.SchedulePage),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
